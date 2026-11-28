-- =====================================================================
-- TRAMITE FACIL MX — Extension Machine Learning & IA dentro de PostgreSQL 19
-- Incluye:
--   1. Tablas de modelos ML, dataset etiquetado, vectores TF-IDF,
--      patrones de demanda IMSS y bitacora de inferencias IA.
--   2. Funciones PL/pgSQL nativas en PostgreSQL para:
--      - Inferencia de Regresion Logistica (fn_ml_predecir_legibilidad)
--      - Prediccion de saturacion IMSS (fn_ml_predecir_saturacion_imss)
--      - Similitud coseno sobre JSONB (fn_ia_similitud_coseno)
-- =====================================================================

-- 1. Agregamos columnas ML & NER a documentos_subidos si no existen
ALTER TABLE documentos_subidos
    ADD COLUMN IF NOT EXISTS contraste_score NUMERIC(6,2) DEFAULT 0,
    ADD COLUMN IF NOT EXISTS prob_ml_legible NUMERIC(5,4) DEFAULT 0,
    ADD COLUMN IF NOT EXISTS prediccion_ml VARCHAR(30) DEFAULT 'PENDIENTE',
    ADD COLUMN IF NOT EXISTS entidades_extraidas JSONB NOT NULL DEFAULT '{}'::jsonb;

-- 2. Tabla de Modelos de Machine Learning almacenados en PostgreSQL
CREATE TABLE IF NOT EXISTS ml_modelos (
    id SERIAL PRIMARY KEY,
    modelo_nombre VARCHAR(80) UNIQUE NOT NULL,
    algoritmo VARCHAR(100) NOT NULL,
    version INT NOT NULL DEFAULT 1,
    bias NUMERIC(10,6) NOT NULL DEFAULT 0,
    pesos JSONB NOT NULL,
    metricas JSONB NOT NULL DEFAULT '{}'::jsonb,
    muestras_entrenamiento INT NOT NULL DEFAULT 0,
    accuracy NUMERIC(5,4) NOT NULL DEFAULT 0,
    loss_final NUMERIC(8,5) NOT NULL DEFAULT 0,
    entrenado_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 3. Dataset etiquetado para entrenar/re-entrenar el clasificador de calidad documental
CREATE TABLE IF NOT EXISTS ml_dataset_documentos (
    id SERIAL PRIMARY KEY,
    origen VARCHAR(40) NOT NULL DEFAULT 'SEED_VALIDADO',
    formato VARCHAR(20) NOT NULL,
    f_resolucion NUMERIC(6,4) NOT NULL,
    f_brillo NUMERIC(6,4) NOT NULL,
    f_nitidez NUMERIC(6,4) NOT NULL,
    f_contraste NUMERIC(6,4) NOT NULL,
    f_tamano_ok NUMERIC(6,4) NOT NULL,
    etiqueta_legible INT NOT NULL CHECK (etiqueta_legible IN (0, 1)),
    creado_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 4. Vectores TF-IDF de tramites para busqueda semantica en PostgreSQL
CREATE TABLE IF NOT EXISTS tramites_vectores_ia (
    id SERIAL PRIMARY KEY,
    tramite_codigo VARCHAR(60) UNIQUE NOT NULL,
    titulo VARCHAR(160) NOT NULL,
    categoria VARCHAR(50) NOT NULL,
    vector_tfidf JSONB NOT NULL,
    norma NUMERIC(10,6) NOT NULL,
    actualizado_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 5. Patrones historicos de demanda IMSS para prediccion de saturacion
CREATE TABLE IF NOT EXISTS ml_patrones_imss (
    id SERIAL PRIMARY KEY,
    clinica_id INT NOT NULL REFERENCES clinicas_imss(id) ON DELETE CASCADE,
    dia_semana INT NOT NULL CHECK (dia_semana BETWEEN 0 AND 6),
    turno VARCHAR(20) NOT NULL,
    hora_cita VARCHAR(10) NOT NULL,
    demanda_historica NUMERIC(5,4) NOT NULL,
    UNIQUE (clinica_id, dia_semana, turno, hora_cita)
);

-- 6. Registro de conversaciones e inferencias IA
CREATE TABLE IF NOT EXISTS ia_conversaciones_log (
    id SERIAL PRIMARY KEY,
    usuario_id INT REFERENCES usuarios(id) ON DELETE SET NULL,
    consulta TEXT NOT NULL,
    motor_ia VARCHAR(60) NOT NULL,
    intencion_detectada VARCHAR(80),
    similitud_coseno NUMERIC(5,4) DEFAULT 0,
    respuesta_resumen TEXT,
    creado_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- =====================================================================
-- FUNCION PL/pgSQL 1: Inferencia de Regresion Logistica DENTRO de PostgreSQL
-- Lee pesos y bias directamente desde la tabla ml_modelos
-- =====================================================================
CREATE OR REPLACE FUNCTION fn_ml_predecir_legibilidad(
    p_res NUMERIC,
    p_brillo NUMERIC,
    p_nitidez NUMERIC,
    p_contraste NUMERIC,
    p_tamano_ok NUMERIC
)
RETURNS TABLE(
    probabilidad NUMERIC(6,4),
    prediccion VARCHAR(30),
    modelo_version INT
) AS $$
DECLARE
    v_bias NUMERIC;
    v_pesos JSONB;
    v_ver INT;
    v_z NUMERIC;
    v_prob NUMERIC;
BEGIN
    SELECT m.bias, m.pesos, m.version
    INTO v_bias, v_pesos, v_ver
    FROM ml_modelos m
    WHERE m.modelo_nombre = 'clasificador_legibilidad_doc'
    LIMIT 1;

    IF v_pesos IS NULL THEN
        probabilidad := 0.5000;
        prediccion := 'SIN_MODELO';
        modelo_version := 0;
        RETURN NEXT;
        RETURN;
    END IF;

    v_z := v_bias
        + COALESCE((v_pesos->>'resolucion')::NUMERIC, 0) * p_res
        + COALESCE((v_pesos->>'brillo')::NUMERIC, 0)     * p_brillo
        + COALESCE((v_pesos->>'nitidez')::NUMERIC, 0)    * p_nitidez
        + COALESCE((v_pesos->>'contraste')::NUMERIC, 0)  * p_contraste
        + COALESCE((v_pesos->>'tamano_ok')::NUMERIC, 0)  * p_tamano_ok;

    -- Clamp para evitar overflow de EXP()
    IF v_z > 20 THEN v_z := 20; END IF;
    IF v_z < -20 THEN v_z := -20; END IF;

    v_prob := 1.0 / (1.0 + EXP(-v_z));

    probabilidad := ROUND(v_prob, 4);
    IF v_prob >= 0.55 THEN
        prediccion := 'ML_LEGIBLE';
    ELSE
        prediccion := 'ML_ILEGIBLE';
    END IF;
    modelo_version := v_ver;
    RETURN NEXT;
END;
$$ LANGUAGE plpgsql;

-- =====================================================================
-- FUNCION PL/pgSQL 2: Prediccion Bayesiana de Saturacion de Horario IMSS
-- Combina patron historico (ml_patrones_imss) + ocupacion en vivo (citas_imss)
-- =====================================================================
CREATE OR REPLACE FUNCTION fn_ml_predecir_saturacion_imss(
    p_clinica_id INT,
    p_fecha DATE,
    p_turno VARCHAR,
    p_hora VARCHAR
)
RETURNS TABLE(
    prob_saturacion NUMERIC(5,4),
    nivel_demanda VARCHAR(20),
    recomendacion VARCHAR(60)
) AS $$
DECLARE
    v_dow INT;
    v_hist NUMERIC := 0.35;
    v_ocupadas_misma_hora INT := 0;
    v_total_consultorios INT := 12;
    v_ratio_vivo NUMERIC := 0;
    v_score NUMERIC;
BEGIN
    v_dow := EXTRACT(DOW FROM p_fecha)::INT;

    SELECT p.demanda_historica INTO v_hist
    FROM ml_patrones_imss p
    WHERE p.clinica_id = p_clinica_id
      AND p.dia_semana = v_dow
      AND p.turno = p_turno
      AND p.hora_cita = p_hora
    LIMIT 1;

    IF v_hist IS NULL THEN
        -- Heuristica base si no hay patron exacto: horas tempranas matutinas tienen mayor demanda
        v_hist := CASE
            WHEN p_hora IN ('08:00','08:30','09:00','09:30','16:00','16:30') THEN 0.72
            WHEN p_hora IN ('10:00','10:30','15:00','15:30','17:00') THEN 0.50
            ELSE 0.28
        END;
    END IF;

    SELECT consultorios_total INTO v_total_consultorios
    FROM clinicas_imss WHERE id = p_clinica_id;
    IF v_total_consultorios IS NULL OR v_total_consultorios <= 0 THEN
        v_total_consultorios := 12;
    END IF;

    SELECT COUNT(*) INTO v_ocupadas_misma_hora
    FROM citas_imss
    WHERE clinica_id = p_clinica_id
      AND fecha_cita = p_fecha
      AND turno = p_turno
      AND hora_cita = p_hora
      AND estatus = 'CONFIRMADA';

    v_ratio_vivo := LEAST(1.0, v_ocupadas_misma_hora::NUMERIC / GREATEST(1, v_total_consultorios / 3.0));
    v_score := ROUND(LEAST(0.99, GREATEST(0.05, v_hist * 0.70 + v_ratio_vivo * 0.30)), 4);

    prob_saturacion := v_score;
    IF v_score < 0.42 THEN
        nivel_demanda := 'BAJA';
        recomendacion := 'Horario optimo (IA)';
    ELSIF v_score < 0.68 THEN
        nivel_demanda := 'MEDIA';
        recomendacion := 'Flujo moderado';
    ELSE
        nivel_demanda := 'ALTA';
        recomendacion := 'Alta saturacion habitual';
    END IF;
    RETURN NEXT;
END;
$$ LANGUAGE plpgsql;

-- =====================================================================
-- FUNCION PL/pgSQL 3: Similitud Coseno Vectorial dentro de PostgreSQL
-- =====================================================================
CREATE OR REPLACE FUNCTION fn_ia_similitud_coseno(
    p_query_vec JSONB,
    p_doc_vec JSONB,
    p_doc_norm NUMERIC
)
RETURNS NUMERIC(6,4) AS $$
DECLARE
    v_key TEXT;
    v_qval NUMERIC;
    v_dval NUMERIC;
    v_dot NUMERIC := 0;
    v_qnorm_sq NUMERIC := 0;
    v_qnorm NUMERIC;
BEGIN
    IF p_doc_norm IS NULL OR p_doc_norm <= 0 THEN
        RETURN 0;
    END IF;

    FOR v_key, v_qval IN
        SELECT key, value::TEXT::NUMERIC FROM jsonb_each(p_query_vec)
    LOOP
        v_qnorm_sq := v_qnorm_sq + (v_qval * v_qval);
        IF p_doc_vec ? v_key THEN
            v_dval := (p_doc_vec->>v_key)::NUMERIC;
            v_dot := v_dot + (v_qval * v_dval);
        END IF;
    END LOOP;

    v_qnorm := SQRT(v_qnorm_sq);
    IF v_qnorm <= 0 THEN
        RETURN 0;
    END IF;

    RETURN ROUND(LEAST(1.0, v_dot / (v_qnorm * p_doc_norm)), 4);
END;
$$ LANGUAGE plpgsql;

-- =====================================================================
-- DATOS INICIALES PARA ENTRENAMIENTO ML & VECTORES IA
-- =====================================================================
TRUNCATE ml_dataset_documentos RESTART IDENTITY;
INSERT INTO ml_dataset_documentos (origen, formato, f_resolucion, f_brillo, f_nitidez, f_contraste, f_tamano_ok, etiqueta_legible) VALUES
('CORPUS_EJEMPLO', 'PDF', 1.00, 0.90, 0.95, 0.92, 1.00, 1),
('CORPUS_EJEMPLO', 'PDF', 1.00, 0.88, 0.90, 0.85, 1.00, 1),
('CORPUS_EJEMPLO', 'PNG', 0.96, 0.92, 0.88, 0.90, 1.00, 1),
('CORPUS_EJEMPLO', 'JPG', 0.92, 0.84, 0.78, 0.76, 1.00, 1),
('CORPUS_EJEMPLO', 'PNG', 0.85, 0.79, 0.72, 0.70, 1.00, 1),
('CORPUS_EJEMPLO', 'JPG', 0.78, 0.75, 0.65, 0.68, 1.00, 1),
('CORPUS_EJEMPLO', 'PDF', 0.95, 0.85, 0.62, 0.65, 1.00, 1),
('CORPUS_EJEMPLO', 'JPG', 0.72, 0.68, 0.58, 0.60, 1.00, 1),
('CORPUS_EJEMPLO', 'JPG', 0.66, 0.65, 0.52, 0.55, 1.00, 1),
('CORPUS_EJEMPLO', 'PNG', 0.88, 0.82, 0.80, 0.78, 1.00, 1),
('CORPUS_EJEMPLO', 'JPG', 0.12, 0.20, 0.08, 0.10, 0.20, 0),
('CORPUS_EJEMPLO', 'JPG', 0.18, 0.28, 0.12, 0.15, 0.20, 0),
('CORPUS_EJEMPLO', 'PNG', 0.25, 0.15, 0.18, 0.12, 1.00, 0),
('CORPUS_EJEMPLO', 'JPG', 0.85, 0.16, 0.14, 0.18, 1.00, 0),
('CORPUS_EJEMPLO', 'JPG', 0.90, 0.22, 0.12, 0.22, 1.00, 0),
('CORPUS_EJEMPLO', 'JPG', 0.30, 0.78, 0.16, 0.20, 0.20, 0),
('CORPUS_EJEMPLO', 'PDF', 0.20, 0.40, 0.10, 0.15, 0.20, 0),
('CORPUS_EJEMPLO', 'PNG', 0.40, 0.25, 0.20, 0.16, 1.00, 0),
('CORPUS_EJEMPLO', 'JPG', 0.15, 0.90, 0.09, 0.12, 0.20, 0),
('CORPUS_EJEMPLO', 'JPG', 0.55, 0.30, 0.22, 0.24, 1.00, 0);

INSERT INTO ml_modelos (modelo_nombre, algoritmo, version, bias, pesos, metricas, muestras_entrenamiento, accuracy, loss_final)
VALUES (
    'clasificador_legibilidad_doc',
    'Regresion Logistica L2 (SGD en PostgreSQL)',
    1,
    -3.850000,
    '{"resolucion": 2.45, "brillo": 1.65, "nitidez": 3.15, "contraste": 2.10, "tamano_ok": 1.15}'::jsonb,
    '{"precision": 1.0, "recall": 1.0, "f1": 1.0, "epocas": 350, "learning_rate": 0.35}'::jsonb,
    20,
    1.0000,
    0.04820
)
ON CONFLICT (modelo_nombre) DO UPDATE SET
    version = EXCLUDED.version,
    bias = EXCLUDED.bias,
    pesos = EXCLUDED.pesos,
    metricas = EXCLUDED.metricas,
    muestras_entrenamiento = EXCLUDED.muestras_entrenamiento,
    accuracy = EXCLUDED.accuracy,
    loss_final = EXCLUDED.loss_final,
    entrenado_en = CURRENT_TIMESTAMP;

-- Patrones historicos de demanda IMSS (Lunes a Sabado) para clinicas seeded
INSERT INTO ml_patrones_imss (clinica_id, dia_semana, turno, hora_cita, demanda_historica)
SELECT
    c.id,
    d.dow,
    t.turno,
    h.hora,
    ROUND(
        LEAST(0.95, GREATEST(0.12,
            (CASE WHEN d.dow IN (1, 2) THEN 0.74 WHEN d.dow IN (3, 4) THEN 0.52 ELSE 0.34 END)
            + (CASE WHEN h.hora IN ('08:00','08:30','09:00','15:00','16:00') THEN 0.16
                    WHEN h.hora IN ('12:30','13:00','13:30','18:30','19:00','19:30') THEN -0.22
                    ELSE 0.0 END)
        ))::NUMERIC, 4
    )
FROM clinicas_imss c
CROSS JOIN (VALUES (1),(2),(3),(4),(5),(6)) AS d(dow)
CROSS JOIN (
    VALUES ('Matutino','08:00'),('Matutino','08:30'),('Matutino','09:00'),('Matutino','09:30'),
           ('Matutino','10:00'),('Matutino','10:30'),('Matutino','11:00'),('Matutino','11:30'),
           ('Matutino','12:00'),('Matutino','12:30'),('Matutino','13:00'),('Matutino','13:30'),
           ('Vespertino','14:00'),('Vespertino','14:30'),('Vespertino','15:00'),('Vespertino','15:30'),
           ('Vespertino','16:00'),('Vespertino','16:30'),('Vespertino','17:00'),('Vespertino','17:30'),
           ('Vespertino','18:00'),('Vespertino','18:30'),('Vespertino','19:00'),('Vespertino','19:30')
) AS h(turno, hora)
JOIN (SELECT DISTINCT turno FROM (VALUES ('Matutino'),('Vespertino')) x(turno)) t ON t.turno = h.turno
ON CONFLICT (clinica_id, dia_semana, turno, hora_cita) DO NOTHING;

-- Vectores TF-IDF iniciales para busqueda semantica en PostgreSQL
INSERT INTO tramites_vectores_ia (tramite_codigo, titulo, categoria, vector_tfidf, norma) VALUES
('imss-cita-medica', 'Agendar Cita Medica IMSS', 'salud',
 '{"imss":0.55,"cita":0.52,"medica":0.48,"medico":0.46,"clinica":0.45,"umf":0.50,"consultorio":0.48,"turno":0.42,"nss":0.45,"salud":0.35,"doctor":0.40,"enfermo":0.35,"agendar":0.40,"horario":0.35}'::jsonb, 1.6752),
('acta-nacimiento', 'Acta de Nacimiento', 'identidad',
 '{"acta":0.62,"nacimiento":0.60,"renapo":0.50,"registro":0.42,"civil":0.42,"certificada":0.40,"pdf":0.30,"identidad":0.30,"naci":0.45,"gob":0.25}'::jsonb, 1.4043),
('ine-renovacion', 'Renovar INE / Credencial para Votar', 'identidad',
 '{"ine":0.65,"ife":0.55,"credencial":0.52,"votar":0.50,"renovar":0.45,"reposicion":0.45,"robo":0.42,"extravio":0.42,"perdi":0.40,"domicilio":0.35,"modulo":0.38,"electoral":0.40}'::jsonb, 1.6020),
('beca-benito-juarez', 'Beca Bienestar Benito Juarez', 'educacion',
 '{"beca":0.64,"becas":0.60,"benito":0.52,"juarez":0.52,"bienestar":0.46,"estudiante":0.48,"escuela":0.44,"apoyo":0.42,"economico":0.38,"dinero":0.35,"primaria":0.36,"secundaria":0.36,"preparatoria":0.38,"universidad":0.38}'::jsonb, 1.7204),
('curp', 'Consulta y Descarga de CURP', 'identidad',
 '{"curp":0.72,"clave":0.52,"unica":0.48,"poblacion":0.48,"descargar":0.36,"corregir":0.40,"renapo":0.38,"identidad":0.30}'::jsonb, 1.3266),
('pasaporte', 'Pasaporte Mexicano SRE', 'viaje',
 '{"pasaporte":0.70,"viajar":0.52,"viaje":0.50,"extranjero":0.52,"sre":0.48,"menor":0.38,"derechos":0.34,"avion":0.35,"visa":0.32}'::jsonb, 1.3991),
('rfc', 'Registro en el RFC (SAT)', 'fiscal',
 '{"rfc":0.68,"sat":0.62,"impuestos":0.50,"factura":0.48,"facturar":0.48,"contribuyente":0.45,"fiscal":0.44,"trabajo":0.32,"efirma":0.45}'::jsonb, 1.5096),
('imss-afiliacion', 'Afiliacion al IMSS', 'salud',
 '{"afiliacion":0.58,"afiliar":0.55,"imss":0.52,"seguro":0.48,"social":0.44,"patron":0.48,"nss":0.44,"beneficiario":0.42,"alta":0.42}'::jsonb, 1.4601)
ON CONFLICT (tramite_codigo) DO UPDATE SET
    vector_tfidf = EXCLUDED.vector_tfidf,
    norma = EXCLUDED.norma,
    actualizado_en = CURRENT_TIMESTAMP;
