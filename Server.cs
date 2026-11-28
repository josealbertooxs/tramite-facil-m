using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace TramiteFacil
{
    internal class Program
    {
        private static string _baseDir;
        private static string _publicDir;
        private static string _uploadsDir;
        private static string _pgBinDir;
        private static string _connString;
        private static PgClient _db;

        private static readonly string[] MedicosMatutino = new string[]
        {
            "Dra. Laura Mendoza Ruiz",
            "Dr. Roberto Carlos Jimenez",
            "Dra. Alejandra Flores Vega",
            "Dr. Eduardo Salinas Castillo",
            "Dra. Mariana Navarro Cruz",
            "Dr. Fernando Delgado Ibarra"
        };

        private static readonly string[] MedicosVespertino = new string[]
        {
            "Dr. Javier Ortega Morales",
            "Dra. Patricia Solis Herrera",
            "Dr. Ricardo Montesinos Leon",
            "Dra. Gabriela Aguirre Rios",
            "Dr. Hector Villalobos Diaz",
            "Dra. Sofia Cardenas Miranda"
        };

        private static readonly string[] HorasMatutino = new string[]
        {
            "08:00", "08:30", "09:00", "09:30", "10:00", "10:30",
            "11:00", "11:30", "12:00", "12:30", "13:00", "13:30"
        };

        private static readonly string[] HorasVespertino = new string[]
        {
            "14:00", "14:30", "15:00", "15:30", "16:00", "16:30",
            "17:00", "17:30", "18:00", "18:30", "19:00", "19:30"
        };

        private class PortalDef
        {
            public string Codigo;
            public string Nombre;
            public string Url;
            public string TramiteRelacionado;
            public string RequisitosResumen;
        }

        private static readonly PortalDef[] PortalesOficiales = new PortalDef[]
        {
            new PortalDef {
                Codigo = "imss",
                Nombre = "IMSS Cita Medica Digital",
                Url = "https://citamedicadigital.imss.gob.mx/",
                TramiteRelacionado = "Citas Medicas y Vigencia de Derechos IMSS",
                RequisitosResumen = "CURP (18 caracteres), NSS (11 digitos) y correo electronico personal"
            },
            new PortalDef {
                Codigo = "renapo",
                Nombre = "RENAPO Acta de Nacimiento",
                Url = "https://www.gob.mx/ActaNacimiento",
                TramiteRelacionado = "Consulta y descarga de Acta de Nacimiento",
                RequisitosResumen = "CURP o datos completos de registro civil (nombre, fecha, entidad)"
            },
            new PortalDef {
                Codigo = "ine",
                Nombre = "INE Sistema de Citas",
                Url = "https://citas.ine.mx/",
                TramiteRelacionado = "Inscripcion, renovacion o reposicion de Credencial para Votar",
                RequisitosResumen = "Acta de nacimiento, comprobante de domicilio (<= 3 meses) e identificacion"
            },
            new PortalDef {
                Codigo = "becas",
                Nombre = "Becas Bienestar Benito Juarez",
                Url = "https://www.becasbenitojuarez.gob.mx/",
                TramiteRelacionado = "Registro y consulta de Becas Educativas Bienestar",
                RequisitosResumen = "CURP del estudiante, constancia escolar vigente, INE del tutor y domicilio"
            },
            new PortalDef {
                Codigo = "sat",
                Nombre = "SAT Portal RFC / e.firma",
                Url = "https://www.sat.gob.mx/",
                TramiteRelacionado = "Inscripcion al RFC y Constancia de Situacion Fiscal",
                RequisitosResumen = "CURP, identificacion oficial vigente y comprobante de domicilio"
            },
            new PortalDef {
                Codigo = "sre",
                Nombre = "SRE Citas Pasaporte",
                Url = "https://citas.sre.gob.mx/",
                TramiteRelacionado = "Cita consular / delegacion para Pasaporte Mexicano",
                RequisitosResumen = "Acta certificada, CURP, INE vigente y comprobante de pago de derechos"
            }
        };

        static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            _baseDir = Path.GetFullPath(Path.Combine(exeDir, ".."));
            if (!Directory.Exists(Path.Combine(_baseDir, "public")) && Directory.Exists(Path.Combine(exeDir, "public")))
            {
                _baseDir = exeDir;
            }

            _publicDir = Path.Combine(_baseDir, "public");
            _uploadsDir = Path.Combine(_baseDir, "uploads");
            if (!Directory.Exists(_uploadsDir)) Directory.CreateDirectory(_uploadsDir);

            string desktopPgsql = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "pgsql", "bin");
            _pgBinDir = Environment.GetEnvironmentVariable("PGSQL_BIN");
            if (string.IsNullOrEmpty(_pgBinDir) || !Directory.Exists(_pgBinDir))
            {
                _pgBinDir = desktopPgsql;
            }

            _connString = "host=127.0.0.1 port=5432 dbname=tramites_mx user=postgres client_encoding=UTF8 connect_timeout=5";
            _db = new PgClient(_pgBinDir, _connString);

            string portEnv = Environment.GetEnvironmentVariable("PORT");
            int port = 8080;
            int parsedPort;
            if (!string.IsNullOrEmpty(portEnv) && int.TryParse(portEnv, out parsedPort)) port = parsedPort;

            HttpListener listener = new HttpListener();
            listener.Prefixes.Add(string.Format("http://localhost:{0}/", port));
            try
            {
                listener.Prefixes.Add(string.Format("http://127.0.0.1:{0}/", port));
                listener.Start();
            }
            catch
            {
                listener = new HttpListener();
                listener.Prefixes.Add(string.Format("http://localhost:{0}/", port));
                listener.Start();
            }

            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("============================================================");
            Console.WriteLine("  TRAMITE FACIL MX — Servidor Web + PostgreSQL 19");
            Console.WriteLine("  URL Sitio Web:    http://localhost:{0}/", port);
            Console.WriteLine("  Carpeta Base:     {0}", _baseDir);
            Console.WriteLine("  Carpeta Uploads:  {0}", _uploadsDir);
            Console.WriteLine("  PostgreSQL Bin:   {0}", _pgBinDir);
            Console.WriteLine("============================================================");

            while (listener.IsListening)
            {
                try
                {
                    HttpListenerContext ctx = listener.GetContext();
                    ThreadPool.QueueUserWorkItem(delegate(object state)
                    {
                        HandleRequest((HttpListenerContext)state);
                    }, ctx);
                }
                catch (HttpListenerException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[WARN] Listener loop: " + ex.Message);
                }
            }
        }

        private static void HandleRequest(HttpListenerContext ctx)
        {
            HttpListenerRequest req = ctx.Request;
            HttpListenerResponse res = ctx.Response;
            string path = req.Url != null ? req.Url.AbsolutePath : "/";

            try
            {
                res.Headers.Add("Access-Control-Allow-Origin", "*");
                res.Headers.Add("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
                res.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

                if (req.HttpMethod == "OPTIONS")
                {
                    res.StatusCode = 204;
                    res.Close();
                    return;
                }

                if (path.StartsWith("/api/"))
                {
                    RouteApi(req, res, path);
                }
                else if (path.StartsWith("/uploads/"))
                {
                    ServeUploadFile(res, path);
                }
                else
                {
                    ServeStaticFile(res, path);
                }
            }
            catch (HttpListenerException)
            {
                try { res.Abort(); } catch { }
            }
            catch (IOException)
            {
                try { res.Abort(); } catch { }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ERROR] " + path + " -> " + ex.Message);
                try
                {
                    WriteJson(res, 500, new Dictionary<string, object> {
                        { "ok", false },
                        { "error", ex.Message }
                    });
                }
                catch
                {
                    try { res.Abort(); } catch { }
                }
            }
        }

        private static void RouteApi(HttpListenerRequest req, HttpListenerResponse res, string path)
        {
            string method = req.HttpMethod.ToUpperInvariant();

            if (path == "/api/health" && method == "GET")
            {
                HandleHealth(res);
                return;
            }
            if (path == "/api/clinicas" && method == "GET")
            {
                List<Dictionary<string, object>> rows = _db.Query(
                    "SELECT id, clave_umf, nombre, direccion, delegacion_estado, codigo_postal_rango, turnos_disponibles, consultorios_total, telefono FROM clinicas_imss ORDER BY id"
                );
                WriteJson(res, 200, new Dictionary<string, object> { { "ok", true }, { "clinicas", rows } });
                return;
            }
            if (path == "/api/usuarios" && method == "GET")
            {
                List<Dictionary<string, object>> rows = _db.Query(
                    "SELECT u.id, u.nombre_completo, u.curp, u.nss, u.email, u.telefono, u.codigo_postal, u.estado, " +
                    "u.clinica_asignada_id, u.turno_asignado, u.consultorio_asignado, to_char(u.created_at, 'YYYY-MM-DD HH24:MI') AS created_at, " +
                    "c.clave_umf, c.nombre AS clinica_nombre, c.direccion AS clinica_direccion, c.delegacion_estado AS clinica_estado " +
                    "FROM usuarios u LEFT JOIN clinicas_imss c ON u.clinica_asignada_id = c.id ORDER BY u.id DESC"
                );
                WriteJson(res, 200, new Dictionary<string, object> { { "ok", true }, { "usuarios", rows } });
                return;
            }
            if (path == "/api/usuarios" && method == "POST")
            {
                HandleCreateUsuario(req, res);
                return;
            }
            if (path == "/api/imss/disponibilidad" && method == "GET")
            {
                HandleImssDisponibilidad(req, res);
                return;
            }
            if (path == "/api/imss/citas" && method == "GET")
            {
                HandleGetCitas(req, res);
                return;
            }
            if (path == "/api/imss/citas" && method == "POST")
            {
                HandleCreateCita(req, res);
                return;
            }
            if (path == "/api/imss/citas/cancelar" && method == "POST")
            {
                HandleCancelCita(req, res);
                return;
            }
            if (path == "/api/tramites-usuario" && method == "GET")
            {
                HandleGetTramitesUsuario(req, res);
                return;
            }
            if (path == "/api/tramites-usuario" && method == "POST")
            {
                HandleCreateTramiteUsuario(req, res);
                return;
            }
            if (path == "/api/documentos" && method == "GET")
            {
                HandleGetDocumentos(req, res);
                return;
            }
            if (path == "/api/documentos/analizar" && method == "POST")
            {
                HandleAnalyzeDocument(req, res);
                return;
            }
            if (path == "/api/portales" && method == "GET")
            {
                HandleGetPortales(res);
                return;
            }
            if (path == "/api/portales/conectar" && method == "POST")
            {
                HandleConnectPortal(req, res);
                return;
            }
            if (path == "/api/db/overview" && method == "GET")
            {
                HandleDbOverview(res);
                return;
            }

            WriteJson(res, 404, new Dictionary<string, object> { { "ok", false }, { "error", "Endpoint no encontrado: " + path } });
        }

        private static void HandleHealth(HttpListenerResponse res)
        {
            Dictionary<string, object> info = _db.QuerySingle(
                "SELECT current_database() AS database, version() AS pg_version, " +
                "current_setting('data_directory') AS data_directory, " +
                "inet_server_port() AS port, " +
                "(SELECT COUNT(*) FROM usuarios) AS total_usuarios, " +
                "(SELECT COUNT(*) FROM clinicas_imss) AS total_clinicas, " +
                "(SELECT COUNT(*) FROM citas_imss WHERE estatus = 'CONFIRMADA') AS total_citas_activas, " +
                "(SELECT COUNT(*) FROM tramites_usuario) AS total_tramites, " +
                "(SELECT COUNT(*) FROM documentos_subidos) AS total_documentos, " +
                "(SELECT COUNT(*) FROM conexiones_portales_gob) AS total_conexiones"
            );
            WriteJson(res, 200, new Dictionary<string, object> {
                { "ok", true },
                { "server", "TramiteFacilServer (.NET + PostgreSQL 19)" },
                { "postgres", info }
            });
        }

        private static void HandleCreateUsuario(HttpListenerRequest req, HttpListenerResponse res)
        {
            Dictionary<string, object> body = ReadJsonBody(req);
            string nombre = GetStr(body, "nombre_completo").Trim();
            string curp = GetStr(body, "curp").Trim().ToUpperInvariant();
            string nss = GetStr(body, "nss").Trim();
            string email = GetStr(body, "email").Trim().ToLowerInvariant();
            string telefono = GetStr(body, "telefono").Trim();
            string cp = GetStr(body, "codigo_postal").Trim();
            string estado = GetStr(body, "estado").Trim();
            int clinicaId = GetInt(body, "clinica_asignada_id", 1);
            string turno = GetStr(body, "turno_asignado").Trim();
            string consultorio = GetStr(body, "consultorio_asignado").Trim();

            if (string.IsNullOrEmpty(nombre) || curp.Length != 18 || !Regex.IsMatch(nss, @"^\d{11}$") || string.IsNullOrEmpty(email))
            {
                WriteJson(res, 400, new Dictionary<string, object> {
                    { "ok", false },
                    { "error", "Verifica tus datos: nombre completo, CURP (18 caracteres), NSS (11 digitos numericos) y correo son obligatorios." }
                });
                return;
            }

            if (turno != "Matutino" && turno != "Vespertino") turno = "Matutino";
            if (string.IsNullOrEmpty(consultorio)) consultorio = "Consultorio 1";
            if (string.IsNullOrEmpty(estado)) estado = "Ciudad de Mexico";

            try
            {
                Dictionary<string, object> inserted = _db.QuerySingle(
                    "INSERT INTO usuarios (nombre_completo, curp, nss, email, telefono, codigo_postal, estado, clinica_asignada_id, turno_asignado, consultorio_asignado) " +
                    "VALUES ($1, $2, $3, $4, $5, $6, $7, $8::int, $9, $10) " +
                    "RETURNING id, nombre_completo, curp, nss, email, telefono, codigo_postal, estado, clinica_asignada_id, turno_asignado, consultorio_asignado",
                    nombre, curp, nss, email, telefono, cp, estado, clinicaId.ToString(), turno, consultorio
                );

                // Fetch full joined record
                Dictionary<string, object> fullUser = _db.QuerySingle(
                    "SELECT u.id, u.nombre_completo, u.curp, u.nss, u.email, u.telefono, u.codigo_postal, u.estado, " +
                    "u.clinica_asignada_id, u.turno_asignado, u.consultorio_asignado, c.clave_umf, c.nombre AS clinica_nombre, c.direccion AS clinica_direccion " +
                    "FROM usuarios u LEFT JOIN clinicas_imss c ON u.clinica_asignada_id = c.id WHERE u.id = $1::int",
                    inserted["id"].ToString()
                );

                WriteJson(res, 201, new Dictionary<string, object> {
                    { "ok", true },
                    { "usuario", fullUser }
                });
            }
            catch (Exception ex)
            {
                string msg = ex.Message;
                if (msg.Contains("duplicate key") || msg.Contains("unique constraint"))
                    msg = "Ya existe un usuario registrado con esa CURP, NSS o correo electronico.";
                WriteJson(res, 409, new Dictionary<string, object> { { "ok", false }, { "error", msg } });
            }
        }

        private static string GetAssignedDoctor(int clinicaId, string turno, string consultorio)
        {
            int num = 1;
            Match m = Regex.Match(consultorio ?? "", @"\d+");
            if (m.Success) int.TryParse(m.Value, out num);
            int idx = Math.Abs(clinicaId * 3 + num) % 6;
            return turno == "Vespertino" ? MedicosVespertino[idx] : MedicosMatutino[idx];
        }

        private static void HandleImssDisponibilidad(HttpListenerRequest req, HttpListenerResponse res)
        {
            string usuarioIdParam = req.QueryString["usuario_id"];
            string clinicaIdParam = req.QueryString["clinica_id"];
            string fechaParam = req.QueryString["fecha"];
            string turnoParam = req.QueryString["turno"];
            string consultorioParam = req.QueryString["consultorio"];
            string especialidadParam = req.QueryString["especialidad"];

            int clinicaId = 1;
            string turno = "Matutino";
            string consultorio = "Consultorio 4";
            string especialidad = string.IsNullOrEmpty(especialidadParam) ? "Medicina Familiar" : especialidadParam;

            int uid;
            if (!string.IsNullOrEmpty(usuarioIdParam) && int.TryParse(usuarioIdParam, out uid))
            {
                Dictionary<string, object> u = _db.QuerySingle(
                    "SELECT clinica_asignada_id, turno_asignado, consultorio_asignado FROM usuarios WHERE id = $1::int",
                    uid.ToString()
                );
                if (u != null)
                {
                    if (u["clinica_asignada_id"] != null) clinicaId = Convert.ToInt32(u["clinica_asignada_id"]);
                    if (u["turno_asignado"] != null) turno = u["turno_asignado"].ToString();
                    if (u["consultorio_asignado"] != null) consultorio = u["consultorio_asignado"].ToString();
                }
            }

            int cidParsed;
            if (!string.IsNullOrEmpty(clinicaIdParam) && int.TryParse(clinicaIdParam, out cidParsed)) clinicaId = cidParsed;
            if (turnoParam == "Matutino" || turnoParam == "Vespertino") turno = turnoParam;
            if (!string.IsNullOrEmpty(consultorioParam)) consultorio = consultorioParam;

            DateTime fecha = DateTime.Today.AddDays(1);
            DateTime parsedFecha;
            if (!string.IsNullOrEmpty(fechaParam) && DateTime.TryParse(fechaParam, out parsedFecha))
            {
                fecha = parsedFecha.Date;
            }
            string fechaStr = fecha.ToString("yyyy-MM-dd");

            Dictionary<string, object> clinica = _db.QuerySingle(
                "SELECT id, clave_umf, nombre, direccion, delegacion_estado, codigo_postal_rango, turnos_disponibles, consultorios_total, telefono " +
                "FROM clinicas_imss WHERE id = $1::int",
                clinicaId.ToString()
            );
            if (clinica == null)
            {
                WriteJson(res, 404, new Dictionary<string, object> { { "ok", false }, { "error", "Clinica IMSS no encontrada" } });
                return;
            }

            List<Dictionary<string, object>> ocupadas = _db.Query(
                "SELECT hora_cita, folio, especialidad, u.nombre_completo AS paciente " +
                "FROM citas_imss c LEFT JOIN usuarios u ON c.usuario_id = u.id " +
                "WHERE c.clinica_id = $1::int AND c.fecha_cita = $2::date AND c.turno = $3 AND c.consultorio = $4 AND c.estatus = 'CONFIRMADA'",
                clinicaId.ToString(), fechaStr, turno, consultorio
            );

            Dictionary<string, Dictionary<string, object>> mapOcupadas = new Dictionary<string, Dictionary<string, object>>();
            foreach (Dictionary<string, object> row in ocupadas)
            {
                string h = row["hora_cita"].ToString();
                mapOcupadas[h] = row;
            }

            string[] horasTurno = turno == "Vespertino" ? HorasVespertino : HorasMatutino;
            List<Dictionary<string, object>> slots = new List<Dictionary<string, object>>();
            int libresCount = 0;

            foreach (string h in horasTurno)
            {
                bool ocupado = mapOcupadas.ContainsKey(h);
                if (!ocupado) libresCount++;
                Dictionary<string, object> slot = new Dictionary<string, object>();
                slot["hora"] = h;
                slot["disponible"] = !ocupado;
                slot["folio_ocupado"] = ocupado ? mapOcupadas[h]["folio"] : null;
                slots.Add(slot);
            }

            // Next 7 days calendar summary (excluding Sundays)
            List<Dictionary<string, object>> calendarDays = new List<Dictionary<string, object>>();
            List<Dictionary<string, object>> weekBusy = _db.Query(
                "SELECT to_char(fecha_cita, 'YYYY-MM-DD') AS fecha, COUNT(*) AS ocupados " +
                "FROM citas_imss " +
                "WHERE clinica_id = $1::int AND turno = $2 AND consultorio = $3 AND estatus = 'CONFIRMADA' " +
                "AND fecha_cita BETWEEN $4::date AND ($4::date + 7) " +
                "GROUP BY fecha_cita",
                clinicaId.ToString(), turno, consultorio, DateTime.Today.ToString("yyyy-MM-dd")
            );
            Dictionary<string, int> busyByDate = new Dictionary<string, int>();
            foreach (Dictionary<string, object> wb in weekBusy)
            {
                busyByDate[wb["fecha"].ToString()] = Convert.ToInt32(wb["ocupados"]);
            }

            string[] diasEs = new string[] { "Dom", "Lun", "Mar", "Mie", "Jue", "Vie", "Sab" };
            for (int d = 0; d < 8; d++)
            {
                DateTime day = DateTime.Today.AddDays(d);
                if (day.DayOfWeek == DayOfWeek.Sunday) continue;
                string dStr = day.ToString("yyyy-MM-dd");
                int occ = busyByDate.ContainsKey(dStr) ? busyByDate[dStr] : 0;
                int free = Math.Max(0, horasTurno.Length - occ);
                calendarDays.Add(new Dictionary<string, object> {
                    { "fecha", dStr },
                    { "etiqueta", string.Format("{0} {1}/{2}", diasEs[(int)day.DayOfWeek], day.Day, day.Month) },
                    { "disponibles", free },
                    { "ocupados", occ },
                    { "total", horasTurno.Length }
                });
            }

            WriteJson(res, 200, new Dictionary<string, object> {
                { "ok", true },
                { "clinica", clinica },
                { "fecha", fechaStr },
                { "turno", turno },
                { "consultorio", consultorio },
                { "especialidad", especialidad },
                { "medico_asignado", GetAssignedDoctor(clinicaId, turno, consultorio) },
                { "libres", libresCount },
                { "total_horarios", horasTurno.Length },
                { "slots", slots },
                { "calendario_dias", calendarDays }
            });
        }

        private static void HandleGetCitas(HttpListenerRequest req, HttpListenerResponse res)
        {
            string usuarioId = req.QueryString["usuario_id"];
            List<Dictionary<string, object>> rows;
            string sqlBase =
                "SELECT ci.id, ci.folio, ci.usuario_id, u.nombre_completo, u.curp, u.nss, " +
                "ci.clinica_id, cl.clave_umf, cl.nombre AS clinica_nombre, cl.direccion AS clinica_direccion, " +
                "ci.especialidad, ci.turno, ci.consultorio, ci.medico_nombre, " +
                "to_char(ci.fecha_cita, 'YYYY-MM-DD') AS fecha_cita, ci.hora_cita, ci.motivo, ci.estatus, " +
                "to_char(ci.creada_en, 'YYYY-MM-DD HH24:MI') AS creada_en " +
                "FROM citas_imss ci " +
                "JOIN usuarios u ON ci.usuario_id = u.id " +
                "JOIN clinicas_imss cl ON ci.clinica_id = cl.id ";

            int uid;
            if (!string.IsNullOrEmpty(usuarioId) && int.TryParse(usuarioId, out uid))
            {
                rows = _db.Query(sqlBase + "WHERE ci.usuario_id = $1::int ORDER BY ci.fecha_cita DESC, ci.hora_cita ASC", uid.ToString());
            }
            else
            {
                rows = _db.Query(sqlBase + "ORDER BY ci.creada_en DESC, ci.fecha_cita ASC");
            }

            WriteJson(res, 200, new Dictionary<string, object> { { "ok", true }, { "citas", rows } });
        }

        private static void HandleCreateCita(HttpListenerRequest req, HttpListenerResponse res)
        {
            Dictionary<string, object> body = ReadJsonBody(req);
            int usuarioId = GetInt(body, "usuario_id", 0);
            int clinicaId = GetInt(body, "clinica_id", 0);
            string especialidad = GetStr(body, "especialidad").Trim();
            string turno = GetStr(body, "turno").Trim();
            string consultorio = GetStr(body, "consultorio").Trim();
            string fechaStr = GetStr(body, "fecha_cita").Trim();
            string hora = GetStr(body, "hora_cita").Trim();
            string motivo = GetStr(body, "motivo").Trim();

            if (usuarioId <= 0 || clinicaId <= 0 || string.IsNullOrEmpty(fechaStr) || string.IsNullOrEmpty(hora))
            {
                WriteJson(res, 400, new Dictionary<string, object> {
                    { "ok", false },
                    { "error", "Selecciona usuario, clinica IMSS, fecha y horario disponible." }
                });
                return;
            }

            DateTime fecha;
            if (!DateTime.TryParse(fechaStr, out fecha) || fecha.Date < DateTime.Today)
            {
                WriteJson(res, 400, new Dictionary<string, object> {
                    { "ok", false },
                    { "error", "La fecha de la cita debe ser hoy o posterior." }
                });
                return;
            }
            if (fecha.DayOfWeek == DayOfWeek.Sunday)
            {
                WriteJson(res, 400, new Dictionary<string, object> {
                    { "ok", false },
                    { "error", "Las clinicas de Medicina Familiar no agendan citas ordinarias en domingo." }
                });
                return;
            }

            if (string.IsNullOrEmpty(especialidad)) especialidad = "Medicina Familiar";
            if (turno != "Matutino" && turno != "Vespertino") turno = "Matutino";
            if (string.IsNullOrEmpty(consultorio)) consultorio = "Consultorio 4";
            if (string.IsNullOrEmpty(motivo)) motivo = "Consulta medica general";

            string medico = GetAssignedDoctor(clinicaId, turno, consultorio);
            string folio = string.Format("IMSS-2026-{0}", new Random().Next(10000, 99999));

            try
            {
                Dictionary<string, object> cita = _db.QuerySingle(
                    "INSERT INTO citas_imss (folio, usuario_id, clinica_id, especialidad, turno, consultorio, medico_nombre, fecha_cita, hora_cita, motivo, estatus) " +
                    "VALUES ($1, $2::int, $3::int, $4, $5, $6, $7, $8::date, $9, $10, 'CONFIRMADA') " +
                    "RETURNING id, folio, to_char(fecha_cita, 'YYYY-MM-DD') AS fecha_cita, hora_cita, turno, consultorio, medico_nombre, especialidad, estatus",
                    folio, usuarioId.ToString(), clinicaId.ToString(), especialidad, turno, consultorio, medico, fecha.ToString("yyyy-MM-dd"), hora, motivo
                );

                // Register procedure in tramites_usuario
                string trmFolio = string.Format("TRM-2026-{0}", new Random().Next(10000, 99999));
                _db.Query(
                    "INSERT INTO tramites_usuario (folio_tramite, usuario_id, tramite_codigo, tramite_nombre, portal_destino, estatus, progreso_pct, notas) " +
                    "VALUES ($1, $2::int, 'imss-cita', $3, 'https://citamedicadigital.imss.gob.mx/', 'COMPLETADO', 100, $4)",
                    trmFolio,
                    usuarioId.ToString(),
                    "Cita Medica IMSS (" + especialidad + ")",
                    string.Format("Folio {0} | {1} {2} | {3} {4}", folio, fecha.ToString("yyyy-MM-dd"), hora, turno, consultorio)
                );

                WriteJson(res, 201, new Dictionary<string, object> {
                    { "ok", true },
                    { "cita", cita }
                });
            }
            catch (Exception ex)
            {
                string msg = ex.Message;
                if (msg.Contains("uq_citas_imss_horario_activo") || msg.Contains("duplicate key"))
                {
                    msg = "Ese horario ya fue ocupado en la misma clinica, turno y consultorio. Elige otra hora disponible.";
                    WriteJson(res, 409, new Dictionary<string, object> { { "ok", false }, { "error", msg } });
                    return;
                }
                WriteJson(res, 500, new Dictionary<string, object> { { "ok", false }, { "error", msg } });
            }
        }

        private static void HandleCancelCita(HttpListenerRequest req, HttpListenerResponse res)
        {
            Dictionary<string, object> body = ReadJsonBody(req);
            int citaId = GetInt(body, "cita_id", 0);
            if (citaId <= 0)
            {
                WriteJson(res, 400, new Dictionary<string, object> { { "ok", false }, { "error", "cita_id requerido" } });
                return;
            }
            Dictionary<string, object> updated = _db.QuerySingle(
                "UPDATE citas_imss SET estatus = 'CANCELADA' WHERE id = $1::int RETURNING id, folio, estatus",
                citaId.ToString()
            );
            WriteJson(res, 200, new Dictionary<string, object> { { "ok", true }, { "cita", updated } });
        }

        private static void HandleGetTramitesUsuario(HttpListenerRequest req, HttpListenerResponse res)
        {
            string usuarioId = req.QueryString["usuario_id"];
            string sql =
                "SELECT t.id, t.folio_tramite, t.usuario_id, u.nombre_completo, u.curp, t.tramite_codigo, t.tramite_nombre, " +
                "t.portal_destino, t.estatus, t.progreso_pct, t.notas, to_char(t.actualizado_en, 'YYYY-MM-DD HH24:MI') AS actualizado_en " +
                "FROM tramites_usuario t JOIN usuarios u ON t.usuario_id = u.id ";
            List<Dictionary<string, object>> rows;
            int uid;
            if (!string.IsNullOrEmpty(usuarioId) && int.TryParse(usuarioId, out uid))
                rows = _db.Query(sql + "WHERE t.usuario_id = $1::int ORDER BY t.actualizado_en DESC", uid.ToString());
            else
                rows = _db.Query(sql + "ORDER BY t.actualizado_en DESC");

            WriteJson(res, 200, new Dictionary<string, object> { { "ok", true }, { "tramites", rows } });
        }

        private static void HandleCreateTramiteUsuario(HttpListenerRequest req, HttpListenerResponse res)
        {
            Dictionary<string, object> body = ReadJsonBody(req);
            int usuarioId = GetInt(body, "usuario_id", 0);
            string codigo = GetStr(body, "tramite_codigo").Trim();
            string nombre = GetStr(body, "tramite_nombre").Trim();
            string portal = GetStr(body, "portal_destino").Trim();
            string notas = GetStr(body, "notas").Trim();

            if (usuarioId <= 0 || string.IsNullOrEmpty(nombre))
            {
                WriteJson(res, 400, new Dictionary<string, object> { { "ok", false }, { "error", "Usuario y nombre del tramite son requeridos." } });
                return;
            }
            if (string.IsNullOrEmpty(codigo)) codigo = "tramite-general";
            if (string.IsNullOrEmpty(portal)) portal = "https://www.gob.mx/";

            string folio = string.Format("TRM-2026-{0}", new Random().Next(10000, 99999));
            Dictionary<string, object> row = _db.QuerySingle(
                "INSERT INTO tramites_usuario (folio_tramite, usuario_id, tramite_codigo, tramite_nombre, portal_destino, estatus, progreso_pct, notas) " +
                "VALUES ($1, $2::int, $3, $4, $5, 'EN_REVISION_DOCUMENTAL', 35, $6) " +
                "RETURNING id, folio_tramite, usuario_id, tramite_codigo, tramite_nombre, portal_destino, estatus, progreso_pct, notas",
                folio, usuarioId.ToString(), codigo, nombre, portal, notas
            );
            WriteJson(res, 201, new Dictionary<string, object> { { "ok", true }, { "tramite", row } });
        }

        private static void HandleGetDocumentos(HttpListenerRequest req, HttpListenerResponse res)
        {
            string usuarioId = req.QueryString["usuario_id"];
            string sql =
                "SELECT d.id, d.usuario_id, u.nombre_completo, d.tramite_id, t.folio_tramite, d.tipo_documento, " +
                "d.nombre_archivo, d.ruta_archivo, d.formato, d.tamano_bytes, d.ancho_px, d.alto_px, " +
                "d.puntaje_calidad, d.nitidez_score, d.brillo_score, d.es_legible, d.estado_validacion, " +
                "d.diagnostico_chatbot, d.sugerencias, to_char(d.subido_en, 'YYYY-MM-DD HH24:MI') AS subido_en " +
                "FROM documentos_subidos d " +
                "JOIN usuarios u ON d.usuario_id = u.id " +
                "LEFT JOIN tramites_usuario t ON d.tramite_id = t.id ";

            List<Dictionary<string, object>> rows;
            int uid;
            if (!string.IsNullOrEmpty(usuarioId) && int.TryParse(usuarioId, out uid))
                rows = _db.Query(sql + "WHERE d.usuario_id = $1::int ORDER BY d.subido_en DESC", uid.ToString());
            else
                rows = _db.Query(sql + "ORDER BY d.subido_en DESC");

            WriteJson(res, 200, new Dictionary<string, object> { { "ok", true }, { "documentos", rows } });
        }

        private static void HandleAnalyzeDocument(HttpListenerRequest req, HttpListenerResponse res)
        {
            Dictionary<string, object> body = ReadJsonBody(req);
            int usuarioId = GetInt(body, "usuario_id", 1);
            int tramiteId = GetInt(body, "tramite_id", 0);
            string tipoDoc = GetStr(body, "tipo_documento").Trim();
            string rawFileName = GetStr(body, "filename").Trim();
            string base64Data = GetStr(body, "content_base64").Trim();

            if (string.IsNullOrEmpty(tipoDoc)) tipoDoc = "Documento Oficial";
            if (string.IsNullOrEmpty(rawFileName) || string.IsNullOrEmpty(base64Data))
            {
                WriteJson(res, 400, new Dictionary<string, object> {
                    { "ok", false },
                    { "error", "Debes adjuntar un archivo PDF, JPG, PNG o WEBP." }
                });
                return;
            }

            // Strip data URI prefix if present (data:image/jpeg;base64,...)
            int commaIdx = base64Data.IndexOf(',');
            if (commaIdx >= 0 && base64Data.Substring(0, commaIdx).Contains("base64"))
            {
                base64Data = base64Data.Substring(commaIdx + 1);
            }

            byte[] fileBytes;
            try
            {
                fileBytes = Convert.FromBase64String(base64Data);
            }
            catch
            {
                WriteJson(res, 400, new Dictionary<string, object> { { "ok", false }, { "error", "Formato Base64 invalido del archivo." } });
                return;
            }

            string safeName = Regex.Replace(Path.GetFileName(rawFileName), @"[^a-zA-Z0-9._-]", "_");
            string storedName = DateTime.Now.ToString("yyyyMMdd_HHmmss_") + safeName;
            string storedPath = Path.Combine(_uploadsDir, storedName);
            File.WriteAllBytes(storedPath, fileBytes);

            DocumentAnalysisResult analysis = DocAnalyzer.Analyze(fileBytes, safeName, tipoDoc);
            JavaScriptSerializer js = new JavaScriptSerializer();
            string sugerenciasJson = js.Serialize(analysis.Sugerencias);

            string tramiteIdParam = tramiteId > 0 ? tramiteId.ToString() : null;
            Dictionary<string, object> inserted = _db.QuerySingle(
                "INSERT INTO documentos_subidos " +
                "(usuario_id, tramite_id, tipo_documento, nombre_archivo, ruta_archivo, formato, tamano_bytes, ancho_px, alto_px, " +
                "puntaje_calidad, nitidez_score, brillo_score, es_legible, estado_validacion, diagnostico_chatbot, sugerencias) " +
                "VALUES ($1::int, $2::int, $3, $4, $5, $6, $7::bigint, $8::int, $9::int, $10::int, $11::numeric, $12::numeric, $13::boolean, $14, $15, $16::jsonb) " +
                "RETURNING id, usuario_id, tramite_id, tipo_documento, nombre_archivo, ruta_archivo, formato, tamano_bytes, ancho_px, alto_px, " +
                "puntaje_calidad, nitidez_score, brillo_score, es_legible, estado_validacion, diagnostico_chatbot, sugerencias, " +
                "to_char(subido_en, 'YYYY-MM-DD HH24:MI') AS subido_en",
                usuarioId.ToString(),
                tramiteIdParam,
                tipoDoc,
                storedName,
                storedPath,
                analysis.Formato,
                analysis.TamanoBytes.ToString(),
                analysis.AnchoPx.ToString(),
                analysis.AltoPx.ToString(),
                analysis.PuntajeCalidad.ToString(),
                analysis.NitidezScore.ToString(System.Globalization.CultureInfo.InvariantCulture),
                analysis.BrilloScore.ToString(System.Globalization.CultureInfo.InvariantCulture),
                analysis.EsLegible ? "true" : "false",
                analysis.EstadoValidacion,
                analysis.DiagnosticoChatbot,
                sugerenciasJson
            );

            // Update linked tramite status if exists
            if (tramiteId > 0)
            {
                string nuevoEstatus = analysis.EsLegible ? "DOCUMENTOS_VALIDADOS" : "EN_REVISION_DOCUMENTAL";
                int nuevoPct = analysis.EsLegible ? 75 : 40;
                _db.Query(
                    "UPDATE tramites_usuario SET estatus = $1, progreso_pct = GREATEST(progreso_pct, $2::int), actualizado_en = CURRENT_TIMESTAMP, notas = $3 WHERE id = $4::int",
                    nuevoEstatus, nuevoPct.ToString(), analysis.DiagnosticoChatbot, tramiteId.ToString()
                );
            }

            WriteJson(res, 201, new Dictionary<string, object> {
                { "ok", true },
                { "documento", inserted },
                { "archivo_url", "/uploads/" + storedName },
                { "metricas", new Dictionary<string, object> {
                    { "formato", analysis.Formato },
                    { "ancho_px", analysis.AnchoPx },
                    { "alto_px", analysis.AltoPx },
                    { "brillo", analysis.BrilloScore },
                    { "contraste", analysis.ContrasteScore },
                    { "nitidez", analysis.NitidezScore },
                    { "puntaje", analysis.PuntajeCalidad },
                    { "es_legible", analysis.EsLegible },
                    { "estado", analysis.EstadoValidacion }
                }}
            });
        }

        private static void HandleGetPortales(HttpListenerResponse res)
        {
            List<Dictionary<string, object>> catalogo = new List<Dictionary<string, object>>();
            foreach (PortalDef p in PortalesOficiales)
            {
                catalogo.Add(new Dictionary<string, object> {
                    { "codigo", p.Codigo },
                    { "nombre", p.Nombre },
                    { "url", p.Url },
                    { "tramite_relacionado", p.TramiteRelacionado },
                    { "requisitos_resumen", p.RequisitosResumen }
                });
            }

            List<Dictionary<string, object>> logs = _db.Query(
                "SELECT c.id, c.usuario_id, u.nombre_completo, c.tramite_id, t.folio_tramite, c.portal_nombre, " +
                "c.url_oficial, c.metodo_conexion, c.estado_http, c.latencia_ms, c.estado_conexion, c.payload_resumen, " +
                "to_char(c.creado_en, 'YYYY-MM-DD HH24:MI') AS creado_en " +
                "FROM conexiones_portales_gob c " +
                "LEFT JOIN usuarios u ON c.usuario_id = u.id " +
                "LEFT JOIN tramites_usuario t ON c.tramite_id = t.id " +
                "ORDER BY c.creado_en DESC LIMIT 25"
            );

            WriteJson(res, 200, new Dictionary<string, object> {
                { "ok", true },
                { "portales", catalogo },
                { "historial", logs }
            });
        }

        private static void HandleConnectPortal(HttpListenerRequest req, HttpListenerResponse res)
        {
            Dictionary<string, object> body = ReadJsonBody(req);
            int usuarioId = GetInt(body, "usuario_id", 1);
            int tramiteId = GetInt(body, "tramite_id", 0);
            string portalCodigo = GetStr(body, "portal_codigo").Trim().ToLowerInvariant();

            PortalDef selected = null;
            foreach (PortalDef p in PortalesOficiales)
            {
                if (p.Codigo == portalCodigo) { selected = p; break; }
            }
            if (selected == null) selected = PortalesOficiales[0];

            Dictionary<string, object> user = _db.QuerySingle(
                "SELECT u.id, u.nombre_completo, u.curp, u.nss, u.email, u.estado, u.turno_asignado, u.consultorio_asignado, " +
                "cl.clave_umf, cl.nombre AS clinica_nombre " +
                "FROM usuarios u LEFT JOIN clinicas_imss cl ON u.clinica_asignada_id = cl.id WHERE u.id = $1::int",
                usuarioId.ToString()
            );

            List<Dictionary<string, object>> validDocs = _db.Query(
                "SELECT id, tipo_documento, nombre_archivo, formato, puntaje_calidad, es_legible " +
                "FROM documentos_subidos WHERE usuario_id = $1::int ORDER BY subido_en DESC LIMIT 10",
                usuarioId.ToString()
            );

            // Real HTTP availability check to the official government portal
            int httpCode = 0;
            int latencyMs = 0;
            string connStatus = "PAQUETE_PREPARADO";
            string probeNote = "Conexion verificada";

            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                HttpWebRequest probe = (HttpWebRequest)WebRequest.Create(selected.Url);
                probe.Method = "HEAD";
                probe.Timeout = 5000;
                probe.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) TramiteFacilMX/1.0";
                probe.AllowAutoRedirect = true;
                using (HttpWebResponse probeRes = (HttpWebResponse)probe.GetResponse())
                {
                    httpCode = (int)probeRes.StatusCode;
                    connStatus = (httpCode >= 200 && httpCode < 400) ? "EN_LINEA" : "RESPUESTA_HTTP_" + httpCode;
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse errRes = wex.Response as HttpWebResponse;
                if (errRes != null)
                {
                    httpCode = (int)errRes.StatusCode;
                    // Gov portals often return 403/405 to HEAD requests from bots while still being online
                    connStatus = (httpCode == 403 || httpCode == 405) ? "EN_LINEA_REQUIERE_NAVEGADOR" : "HTTP_" + httpCode;
                    probeNote = "El portal respondio HTTP " + httpCode + " (requiere sesion ciudadana directa en navegador).";
                    errRes.Close();
                }
                else
                {
                    connStatus = "SIN_ACCESO_EXTERNO";
                    probeNote = "No se pudo establecer conexion externa (" + wex.Message + "). Paquete guardado localmente en PostgreSQL.";
                }
            }
            catch (Exception ex)
            {
                connStatus = "ERROR_RED";
                probeNote = ex.Message;
            }
            sw.Stop();
            latencyMs = (int)sw.ElapsedMilliseconds;

            List<Dictionary<string, object>> docsResumen = new List<Dictionary<string, object>>();
            int legiblesCount = 0;
            foreach (Dictionary<string, object> d in validDocs)
            {
                bool leg = d["es_legible"] != null && Convert.ToBoolean(d["es_legible"]);
                if (leg) legiblesCount++;
                docsResumen.Add(new Dictionary<string, object> {
                    { "tipo", d["tipo_documento"] },
                    { "archivo", d["nombre_archivo"] },
                    { "puntaje", d["puntaje_calidad"] },
                    { "legible", leg }
                });
            }

            Dictionary<string, object> payloadObj = new Dictionary<string, object> {
                { "ciudadano", user },
                { "documentos_en_expediente", docsResumen },
                { "documentos_legibles", legiblesCount },
                { "nota_integracion", probeNote },
                { "autenticacion_requerida", "CURP / NSS / Llave MX directamente en el portal oficial" },
                { "timestamp", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") }
            };

            JavaScriptSerializer js = new JavaScriptSerializer();
            string payloadJson = js.Serialize(payloadObj);
            string tramiteIdParam = tramiteId > 0 ? tramiteId.ToString() : null;

            Dictionary<string, object> logRow = _db.QuerySingle(
                "INSERT INTO conexiones_portales_gob (usuario_id, tramite_id, portal_nombre, url_oficial, metodo_conexion, estado_http, latencia_ms, estado_conexion, payload_resumen) " +
                "VALUES ($1::int, $2::int, $3, $4, 'VERIFICACION_HTTP_Y_PAQUETE_DATOS', $5::int, $6::int, $7, $8::jsonb) " +
                "RETURNING id, portal_nombre, url_oficial, estado_http, latencia_ms, estado_conexion, payload_resumen, to_char(creado_en, 'YYYY-MM-DD HH24:MI') AS creado_en",
                usuarioId.ToString(),
                tramiteIdParam,
                selected.Nombre,
                selected.Url,
                httpCode.ToString(),
                latencyMs.ToString(),
                connStatus,
                payloadJson
            );

            if (tramiteId > 0)
            {
                _db.Query(
                    "UPDATE tramites_usuario SET estatus = 'ENVIADO_A_PORTAL', progreso_pct = GREATEST(progreso_pct, 90), actualizado_en = CURRENT_TIMESTAMP WHERE id = $1::int",
                    tramiteId.ToString()
                );
            }

            WriteJson(res, 201, new Dictionary<string, object> {
                { "ok", true },
                { "conexion", logRow },
                { "nota", probeNote }
            });
        }

        private static void HandleDbOverview(HttpListenerResponse res)
        {
            Dictionary<string, object> meta = _db.QuerySingle(
                "SELECT current_database() AS database, current_setting('data_directory') AS data_directory, " +
                "version() AS pg_version, pg_size_pretty(pg_database_size(current_database())) AS db_size"
            );

            List<Dictionary<string, object>> usuarios = _db.Query(
                "SELECT u.id, u.nombre_completo, u.curp, u.nss, u.email, u.estado, c.clave_umf AS clinica, u.turno_asignado, u.consultorio_asignado " +
                "FROM usuarios u LEFT JOIN clinicas_imss c ON u.clinica_asignada_id = c.id ORDER BY u.id DESC LIMIT 20"
            );
            List<Dictionary<string, object>> clinicas = _db.Query(
                "SELECT id, clave_umf, nombre, delegacion_estado, turnos_disponibles, consultorios_total FROM clinicas_imss ORDER BY id"
            );
            List<Dictionary<string, object>> citas = _db.Query(
                "SELECT ci.id, ci.folio, u.nombre_completo AS paciente, cl.clave_umf AS clinica, ci.especialidad, ci.turno, ci.consultorio, " +
                "to_char(ci.fecha_cita, 'YYYY-MM-DD') AS fecha_cita, ci.hora_cita, ci.estatus " +
                "FROM citas_imss ci JOIN usuarios u ON ci.usuario_id = u.id JOIN clinicas_imss cl ON ci.clinica_id = cl.id ORDER BY ci.id DESC LIMIT 25"
            );
            List<Dictionary<string, object>> tramites = _db.Query(
                "SELECT t.id, t.folio_tramite, u.nombre_completo AS ciudadano, t.tramite_nombre, t.estatus, t.progreso_pct, t.portal_destino " +
                "FROM tramites_usuario t JOIN usuarios u ON t.usuario_id = u.id ORDER BY t.id DESC LIMIT 25"
            );
            List<Dictionary<string, object>> docs = _db.Query(
                "SELECT d.id, u.nombre_completo AS ciudadano, d.tipo_documento, d.nombre_archivo, d.formato, d.tamano_bytes, " +
                "d.ancho_px, d.alto_px, d.puntaje_calidad, d.es_legible, d.estado_validacion, d.ruta_archivo " +
                "FROM documentos_subidos d JOIN usuarios u ON d.usuario_id = u.id ORDER BY d.id DESC LIMIT 25"
            );
            List<Dictionary<string, object>> conexiones = _db.Query(
                "SELECT id, portal_nombre, url_oficial, estado_http, latencia_ms, estado_conexion, to_char(creado_en, 'YYYY-MM-DD HH24:MI') AS creado_en " +
                "FROM conexiones_portales_gob ORDER BY id DESC LIMIT 25"
            );

            WriteJson(res, 200, new Dictionary<string, object> {
                { "ok", true },
                { "meta", meta },
                { "uploads_dir", _uploadsDir },
                { "tablas", new Dictionary<string, object> {
                    { "usuarios", usuarios },
                    { "clinicas_imss", clinicas },
                    { "citas_imss", citas },
                    { "tramites_usuario", tramites },
                    { "documentos_subidos", docs },
                    { "conexiones_portales_gob", conexiones }
                }}
            });
        }

        private static void ServeUploadFile(HttpListenerResponse res, string urlPath)
        {
            string rel = Uri.UnescapeDataString(urlPath.Substring("/uploads/".Length));
            string fileName = Path.GetFileName(rel);
            string fullPath = Path.Combine(_uploadsDir, fileName);
            if (!File.Exists(fullPath))
            {
                res.StatusCode = 404;
                res.Close();
                return;
            }
            ServeFileBytes(res, fullPath);
        }

        private static void ServeStaticFile(HttpListenerResponse res, string urlPath)
        {
            string clean = urlPath == "/" ? "index.html" : urlPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            string fullPath = Path.GetFullPath(Path.Combine(_publicDir, clean));
            if (!fullPath.StartsWith(_publicDir, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
            {
                res.StatusCode = 404;
                byte[] notFound = Encoding.UTF8.GetBytes("404 Not Found");
                res.OutputStream.Write(notFound, 0, notFound.Length);
                res.Close();
                return;
            }
            ServeFileBytes(res, fullPath);
        }

        private static void ServeFileBytes(HttpListenerResponse res, string fullPath)
        {
            string ext = Path.GetExtension(fullPath).ToLowerInvariant();
            string contentType = "application/octet-stream";
            if (ext == ".html") contentType = "text/html; charset=utf-8";
            else if (ext == ".css") contentType = "text/css; charset=utf-8";
            else if (ext == ".js") contentType = "application/javascript; charset=utf-8";
            else if (ext == ".json") contentType = "application/json; charset=utf-8";
            else if (ext == ".png") contentType = "image/png";
            else if (ext == ".jpg" || ext == ".jpeg") contentType = "image/jpeg";
            else if (ext == ".webp") contentType = "image/webp";
            else if (ext == ".pdf") contentType = "application/pdf";
            else if (ext == ".svg") contentType = "image/svg+xml";

            byte[] data = File.ReadAllBytes(fullPath);
            try
            {
                res.ContentType = contentType;
                res.ContentLength64 = data.Length;
                res.StatusCode = 200;
                res.OutputStream.Write(data, 0, data.Length);
                res.Close();
            }
            catch
            {
                try { res.Abort(); } catch { }
            }
        }

        private static Dictionary<string, object> ReadJsonBody(HttpListenerRequest req)
        {
            using (StreamReader reader = new StreamReader(req.InputStream, Encoding.UTF8))
            {
                string raw = reader.ReadToEnd();
                if (string.IsNullOrEmpty(raw)) return new Dictionary<string, object>();
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = 50 * 1024 * 1024;
                object parsed = js.DeserializeObject(raw);
                Dictionary<string, object> dict = parsed as Dictionary<string, object>;
                return dict ?? new Dictionary<string, object>();
            }
        }

        private static void WriteJson(HttpListenerResponse res, int statusCode, object payload)
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = 50 * 1024 * 1024;
            string json = js.Serialize(payload);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            try
            {
                res.ContentType = "application/json; charset=utf-8";
                res.ContentLength64 = bytes.Length;
                res.StatusCode = statusCode;
                res.OutputStream.Write(bytes, 0, bytes.Length);
                res.Close();
            }
            catch
            {
                try { res.Abort(); } catch { }
            }
        }

        private static string GetStr(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return string.Empty;
            return dict[key].ToString();
        }

        private static int GetInt(Dictionary<string, object> dict, string key, int fallback)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return fallback;
            int val;
            if (int.TryParse(dict[key].ToString(), out val)) return val;
            return fallback;
        }
    }
}
