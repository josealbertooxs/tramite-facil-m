using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace TramiteFacil
{
    public class DocumentAnalysisResult
    {
        public string Formato { get; set; }
        public long TamanoBytes { get; set; }
        public int AnchoPx { get; set; }
        public int AltoPx { get; set; }
        public int PuntajeCalidad { get; set; }
        public double NitidezScore { get; set; }
        public double BrilloScore { get; set; }
        public double ContrasteScore { get; set; }
        public bool EsLegible { get; set; }
        public string EstadoValidacion { get; set; }
        public string DiagnosticoChatbot { get; set; }
        public List<string> Sugerencias { get; set; }
    }

    public static class DocAnalyzer
    {
        public static DocumentAnalysisResult Analyze(byte[] data, string fileName, string tipoDocumento)
        {
            DocumentAnalysisResult res = new DocumentAnalysisResult();
            res.TamanoBytes = data != null ? data.Length : 0;
            res.Sugerencias = new List<string>();
            res.AnchoPx = 0;
            res.AltoPx = 0;

            string ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant().TrimStart('.');
            if (ext == "jpeg") ext = "jpg";

            if (data == null || data.Length < 16)
            {
                res.Formato = string.IsNullOrEmpty(ext) ? "DESCONOCIDO" : ext.ToUpperInvariant();
                res.PuntajeCalidad = 0;
                res.EsLegible = false;
                res.EstadoValidacion = "RECHAZADO_ILEGIBLE";
                res.DiagnosticoChatbot = "El archivo esta vacio o danado (menos de 16 bytes). Vuelve a descargarlo o tomar la fotografia.";
                res.Sugerencias.Add("Sube un archivo valido en formato PDF, JPG o PNG.");
                return res;
            }

            string detected = DetectMagicFormat(data);
            res.Formato = !string.IsNullOrEmpty(detected) ? detected : ext.ToUpperInvariant();

            if (detected == "UNKNOWN")
            {
                res.PuntajeCalidad = 10;
                res.EsLegible = false;
                res.EstadoValidacion = "RECHAZADO_ILEGIBLE";
                res.DiagnosticoChatbot = "El archivo no corresponde a una imagen (JPG/PNG/BMP/WEBP) ni a un documento PDF valido.";
                res.Sugerencias.Add("Convierte o exporta tu documento en PDF oficial o fotografia JPG/PNG.");
                return res;
            }

            if (detected == "PDF")
            {
                AnalyzePdf(data, tipoDocumento, res);
            }
            else if (detected == "WEBP")
            {
                AnalyzeWebp(data, tipoDocumento, res);
            }
            else
            {
                AnalyzeRasterImage(data, detected, tipoDocumento, res);
            }

            return res;
        }

        private static string DetectMagicFormat(byte[] data)
        {
            // PDF: %PDF-
            if (data.Length >= 5 && data[0] == 0x25 && data[1] == 0x50 && data[2] == 0x44 && data[3] == 0x46 && data[4] == 0x2D)
                return "PDF";
            // JPEG: FF D8 FF
            if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
                return "JPG";
            // PNG: 89 50 4E 47 0D 0A 1A 0A
            if (data.Length >= 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47)
                return "PNG";
            // BMP: BM
            if (data.Length >= 2 && data[0] == 0x42 && data[1] == 0x4D)
                return "BMP";
            // GIF: GIF8
            if (data.Length >= 4 && data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x38)
                return "GIF";
            // WEBP: RIFF....WEBP
            if (data.Length >= 12 && data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46 &&
                data[8] == 0x57 && data[9] == 0x45 && data[10] == 0x42 && data[11] == 0x50)
                return "WEBP";

            return "UNKNOWN";
        }

        private static void AnalyzeRasterImage(byte[] data, string format, string tipoDocumento, DocumentAnalysisResult res)
        {
            try
            {
                using (MemoryStream ms = new MemoryStream(data))
                using (Bitmap bmp = new Bitmap(ms))
                {
                    res.AnchoPx = bmp.Width;
                    res.AltoPx = bmp.Height;

                    // Sample grid for brightness/contrast + adjacent 1px neighbors for true edge sharpness
                    int stepX = Math.Max(1, (bmp.Width - 1) / 180);
                    int stepY = Math.Max(1, (bmp.Height - 1) / 180);
                    int cols = Math.Max(2, (bmp.Width - 1) / stepX);
                    int rows = Math.Max(2, (bmp.Height - 1) / stepY);

                    double[] samples = new double[rows * cols];
                    double sumLum = 0;
                    double edgeSum = 0;
                    int strongEdgeCount = 0;
                    int count = 0;

                    for (int r = 0; r < rows; r++)
                    {
                        int py = Math.Min(bmp.Height - 2, r * stepY);
                        for (int c = 0; c < cols; c++)
                        {
                            int px = Math.Min(bmp.Width - 2, c * stepX);
                            Color col = bmp.GetPixel(px, py);
                            Color colRight = bmp.GetPixel(px + 1, py);
                            Color colDown = bmp.GetPixel(px, py + 1);

                            double y = 0.299 * col.R + 0.587 * col.G + 0.114 * col.B;
                            double yr = 0.299 * colRight.R + 0.587 * colRight.G + 0.114 * colRight.B;
                            double yd = 0.299 * colDown.R + 0.587 * colDown.G + 0.114 * colDown.B;

                            samples[count] = y;
                            sumLum += y;

                            double grad = Math.Abs(yr - y) + Math.Abs(yd - y);
                            edgeSum += grad;
                            if (grad > 28.0) strongEdgeCount++;
                            count++;
                        }
                    }

                    double meanLum = sumLum / Math.Max(1, count);
                    double sqDiffSum = 0;
                    for (int i = 0; i < count; i++)
                    {
                        double d = samples[i] - meanLum;
                        sqDiffSum += d * d;
                    }

                    double stdDev = Math.Sqrt(sqDiffSum / Math.Max(1, count));
                    double avgEdge = edgeSum / Math.Max(1, count);
                    double edgeDensity = ((double)strongEdgeCount / Math.Max(1, count)) * 100.0;
                    double sharpness = Math.Round(avgEdge * 1.4 + edgeDensity * 2.2, 2);

                    res.BrilloScore = Math.Round(meanLum, 2);
                    res.ContrasteScore = Math.Round(stdDev, 2);
                    res.NitidezScore = sharpness;

                    // Compute quality score (0..100)
                    int score = 100;
                    int maxDim = Math.Max(bmp.Width, bmp.Height);
                    int minDim = Math.Min(bmp.Width, bmp.Height);

                    if (maxDim < 450 || minDim < 300)
                    {
                        score -= 42;
                        res.Sugerencias.Add(string.Format("Resolucion muy baja ({0}x{1} px). Los textos pequenos como CURP o folio se veran pixelados; usa al menos 1000x700 px.", bmp.Width, bmp.Height));
                    }
                    else if (maxDim < 900 || minDim < 550)
                    {
                        score -= 18;
                        res.Sugerencias.Add(string.Format("Resolucion media ({0}x{1} px). Recomendamos 1200 px o mas para mayor legibilidad al imprimir o validar.", bmp.Width, bmp.Height));
                    }

                    // A white-paper digital scan legitimately has high brightness (>235) as long as text contrast exists
                    bool whitePaperWithText = meanLum > 235 && stdDev >= 18;
                    if (meanLum < 55)
                    {
                        score -= 28;
                        res.Sugerencias.Add(string.Format("Imagen muy oscura (brillo {0}/255). Toma la foto en un lugar bien iluminado sin sombras encima del documento.", Math.Round(meanLum, 0)));
                    }
                    else if (meanLum > 242 && !whitePaperWithText)
                    {
                        score -= 26;
                        res.Sugerencias.Add(string.Format("Imagen quemada o sobreexpuesta (brillo {0}/255). Evita usar flash directo porque borra sellos y letras.", Math.Round(meanLum, 0)));
                    }
                    else if (meanLum < 80)
                    {
                        score -= 10;
                        res.Sugerencias.Add("Iluminacion ligeramente baja. Mejora la luz natural para que el contraste del texto destaque mejor.");
                    }

                    if (stdDev < 14)
                    {
                        score -= 28;
                        res.Sugerencias.Add("Contraste muy bajo (documento opaco o casi en blanco). Asegurate de que las letras se distingan claramente del fondo.");
                    }
                    else if (stdDev < 22)
                    {
                        score -= 8;
                        res.Sugerencias.Add("Contraste moderado. Procura colocar el papel sobre una superficie firme y con buena luz.");
                    }

                    if (sharpness < 3.5)
                    {
                        score -= 30;
                        res.Sugerencias.Add("Imagen borrosa o desenfocada. Apoya el telefono, limpia el lente y espera a que enfoque las letras antes de capturar.");
                    }
                    else if (sharpness < 6.5)
                    {
                        score -= 10;
                        res.Sugerencias.Add("Nitidez aceptable pero mejorable. Verifica haciendo zoom que tu nombre, CURP y codigos QR se lean sin esfuerzo.");
                    }

                    if (data.Length > 5 * 1024 * 1024)
                    {
                        score -= 10;
                        res.Sugerencias.Add(string.Format("El archivo pesa {0:0.0} MB. Portales como gob.mx o IMSS suelen limitar cargas a 2-5 MB; conviene comprimirlo ligeramente.", data.Length / (1024.0 * 1024.0)));
                    }
                    else if (data.Length < 10 * 1024)
                    {
                        score -= 15;
                        res.Sugerencias.Add("Archivo demasiado liviano (<10 KB), puede tener compresion agresiva (ej. foto reenviada varias veces por WhatsApp).");
                    }

                    if (score < 0) score = 0;
                    if (score > 100) score = 100;
                    res.PuntajeCalidad = score;

                    bool legible = score >= 62 && minDim >= 300 && stdDev >= 14 && sharpness >= 3.5 && meanLum >= 42 && (meanLum <= 242 || whitePaperWithText);
                    res.EsLegible = legible;

                    if (legible && score >= 80)
                    {
                        res.EstadoValidacion = "APROBADO_LEGIBLE";
                        res.DiagnosticoChatbot = string.Format("Excelente calidad para tu {0} ({1}, {2}x{3} px, puntaje {4}/100). La iluminacion, contraste y nitidez permiten leer los datos oficiales sin problema.", tipoDocumento, format, bmp.Width, bmp.Height, score);
                        if (res.Sugerencias.Count == 0)
                            res.Sugerencias.Add("Documento listo para integrarse a tu expediente y enviarse al portal gubernamental correspondiente.");
                    }
                    else if (legible)
                    {
                        res.EstadoValidacion = "ACEPTABLE_CON_OBSERVACIONES";
                        res.DiagnosticoChatbot = string.Format("Tu {0} es legible (puntaje {1}/100, {2}x{3} px), pero tiene puntos de mejora antes de enviarlo a un portal oficial.", tipoDocumento, score, bmp.Width, bmp.Height);
                    }
                    else
                    {
                        res.EstadoValidacion = "RECHAZADO_ILEGIBLE";
                        res.DiagnosticoChatbot = string.Format("Atencion: tu {0} obtuvo {1}/100 y podria ser rechazado por baja legibilidad ({2}x{3} px). Sigue las recomendaciones del asistente y vuelve a subirlo.", tipoDocumento, score, bmp.Width, bmp.Height);
                    }
                }
            }
            catch (Exception ex)
            {
                res.PuntajeCalidad = 15;
                res.EsLegible = false;
                res.EstadoValidacion = "RECHAZADO_ILEGIBLE";
                res.DiagnosticoChatbot = "No se pudo decodificar la imagen (" + ex.Message + "). Puede estar danada o incompleta.";
                res.Sugerencias.Add("Exporta nuevamente el archivo como JPG o PNG estandar.");
            }
        }

        private static void AnalyzeWebp(byte[] data, string tipoDocumento, DocumentAnalysisResult res)
        {
            int score = 78;
            res.BrilloScore = 128;
            res.ContrasteScore = 40;
            res.NitidezScore = 12;

            if (data.Length < 15 * 1024)
            {
                score -= 30;
                res.Sugerencias.Add("Archivo WEBP muy pequeno; la resolucion puede ser insuficiente para leer texto oficial.");
            }
            if (data.Length > 5 * 1024 * 1024)
            {
                score -= 10;
                res.Sugerencias.Add("El archivo excede 5 MB. Conviene convertirlo a JPG optimizado o PDF.");
            }
            res.Sugerencias.Add("Tip gubernamental: la mayoria de los portales (.gob.mx, INE, IMSS) prefieren PDF o JPG/PNG en lugar de WEBP.");

            res.PuntajeCalidad = score;
            res.EsLegible = score >= 60;
            res.EstadoValidacion = res.EsLegible ? "ACEPTABLE_CON_OBSERVACIONES" : "RECHAZADO_ILEGIBLE";
            res.DiagnosticoChatbot = string.Format("Archivo WEBP valido detectado para {0} ({1:0.0} KB). Es aceptado para prueba, aunque te sugiero convertirlo a PDF o JPG antes de subirlo a portales oficiales.", tipoDocumento, data.Length / 1024.0);
        }

        private static void AnalyzePdf(byte[] data, string tipoDocumento, DocumentAnalysisResult res)
        {
            // Inspect ASCII structure tokens inside PDF bytes
            string content = Encoding.ASCII.GetString(data);
            bool hasEof = content.LastIndexOf("%%EOF", StringComparison.Ordinal) >= Math.Max(0, content.Length - 4096);
            bool isEncrypted = content.Contains("/Encrypt");
            bool hasFontOrText = content.Contains("/Font") || content.Contains("BT\n") || content.Contains("BT\r") || content.Contains("/ToUnicode");
            bool hasEmbeddedImage = content.Contains("/Subtype /Image") || content.Contains("/Subtype/Image");
            int pageCount = Regex.Matches(content, @"/Type\s*/Page\b").Count;
            if (pageCount == 0) pageCount = 1;

            int score = 92;
            res.BrilloScore = 240;
            res.ContrasteScore = hasFontOrText ? 90 : 55;
            res.NitidezScore = hasFontOrText ? 28.0 : 14.0;

            if (!hasEof)
            {
                score -= 35;
                res.Sugerencias.Add("El PDF parece truncado o incompleto (no se encontro marca %%EOF al final). Vuelve a descargarlo desde el portal.");
            }

            if (isEncrypted)
            {
                score -= 50;
                res.Sugerencias.Add("El PDF esta protegido con contrasena (/Encrypt). Los portales del gobierno rechazan PDFs cifrados; guardalo sin clave.");
            }

            if (data.Length < 2048)
            {
                score -= 35;
                res.Sugerencias.Add("El PDF pesa menos de 2 KB; podria estar en blanco o sin contenido real.");
            }
            else if (data.Length > 5 * 1024 * 1024)
            {
                score -= 18;
                res.Sugerencias.Add(string.Format("El PDF pesa {0:0.0} MB. Portales como gob.mx, IMSS y Becas Benito Juarez suelen poner limite de 2 a 5 MB.", data.Length / (1024.0 * 1024.0)));
            }

            if (hasFontOrText)
            {
                res.Sugerencias.Add(string.Format("PDF nativo con texto digital seleccionable detectado ({0} pagina(s)). Ideal para OCR y Document AI.", pageCount));
            }
            else if (hasEmbeddedImage)
            {
                score -= 8;
                res.Sugerencias.Add(string.Format("PDF escaneado basado en imagen ({0} pagina(s)). Verifica que el escaneo sea de al menos 200-300 DPI y sin bordes cortados.", pageCount));
            }

            if (score < 0) score = 0;
            if (score > 100) score = 100;
            res.PuntajeCalidad = score;

            bool legible = score >= 60 && !isEncrypted && data.Length >= 1024;
            res.EsLegible = legible;

            if (legible && score >= 82)
            {
                res.EstadoValidacion = "APROBADO_LEGIBLE";
                res.DiagnosticoChatbot = string.Format("PDF valido y altamente legible para {0} ({1} pag., {2:0.0} KB, puntaje {3}/100). Cumple con el formato estandar de los portales oficiales.", tipoDocumento, pageCount, data.Length / 1024.0, score);
            }
            else if (legible)
            {
                res.EstadoValidacion = "ACEPTABLE_CON_OBSERVACIONES";
                res.DiagnosticoChatbot = string.Format("PDF legible para {0} (puntaje {1}/100), pero revisa las sugerencias del asistente antes de enviarlo.", tipoDocumento, score);
            }
            else
            {
                res.EstadoValidacion = "RECHAZADO_ILEGIBLE";
                res.DiagnosticoChatbot = string.Format("El PDF para {0} presenta problemas de estructura o seguridad (puntaje {1}/100) y sera rechazado por el portal oficial.", tipoDocumento, score);
            }
        }
    }
}
