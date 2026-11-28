-- =====================================================================
-- TRAMITE FACIL MX — Base de Datos Relacional en PostgreSQL 19
-- Esquema completo: Usuarios, Clinicas IMSS, Citas Medicas,
-- Tramites Ciudadanos, Documentos (Calidad/Legibilidad) y Portales Gob
-- =====================================================================

DROP TABLE IF EXISTS conexiones_portales_gob CASCADE;
DROP TABLE IF EXISTS documentos_subidos CASCADE;
DROP TABLE IF EXISTS citas_imss CASCADE;
DROP TABLE IF EXISTS tramites_usuario CASCADE;
DROP TABLE IF EXISTS usuarios CASCADE;
DROP TABLE IF EXISTS clinicas_imss CASCADE;

-- 1. Catalogo de Clinicas / UMF del IMSS
CREATE TABLE clinicas_imss (
    id SERIAL PRIMARY KEY,
    clave_umf VARCHAR(20) UNIQUE NOT NULL,
    nombre VARCHAR(160) NOT NULL,
    direccion TEXT NOT NULL,
    delegacion_estado VARCHAR(80) NOT NULL,
    codigo_postal_rango VARCHAR(40) NOT NULL,
    turnos_disponibles VARCHAR(80) NOT NULL DEFAULT 'Matutino, Vespertino',
    consultorios_total INT NOT NULL DEFAULT 12,
    telefono VARCHAR(30)
);

-- 2. Usuarios / Ciudadanos Registrados
CREATE TABLE usuarios (
    id SERIAL PRIMARY KEY,
    nombre_completo VARCHAR(150) NOT NULL,
    curp VARCHAR(18) UNIQUE NOT NULL,
    nss VARCHAR(11) UNIQUE NOT NULL,
    email VARCHAR(150) UNIQUE NOT NULL,
    telefono VARCHAR(20),
    codigo_postal VARCHAR(10),
    estado VARCHAR(80) NOT NULL DEFAULT 'Ciudad de Mexico',
    clinica_asignada_id INT REFERENCES clinicas_imss(id) ON DELETE SET NULL,
    turno_asignado VARCHAR(20) NOT NULL DEFAULT 'Matutino' CHECK (turno_asignado IN ('Matutino', 'Vespertino')),
    consultorio_asignado VARCHAR(25) NOT NULL DEFAULT 'Consultorio 1',
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 3. Tramites Registrados por el Usuario
CREATE TABLE tramites_usuario (
    id SERIAL PRIMARY KEY,
    folio_tramite VARCHAR(35) UNIQUE NOT NULL,
    usuario_id INT NOT NULL REFERENCES usuarios(id) ON DELETE CASCADE,
    tramite_codigo VARCHAR(60) NOT NULL,
    tramite_nombre VARCHAR(150) NOT NULL,
    portal_destino VARCHAR(160) NOT NULL,
    estatus VARCHAR(40) NOT NULL DEFAULT 'EN_REVISION_DOCUMENTAL',
    progreso_pct INT NOT NULL DEFAULT 25 CHECK (progreso_pct BETWEEN 0 AND 100),
    notas TEXT,
    creado_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    actualizado_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 4. Citas Medicas del IMSS (con clinica asignada, turno y consultorio)
CREATE TABLE citas_imss (
    id SERIAL PRIMARY KEY,
    folio VARCHAR(35) UNIQUE NOT NULL,
    usuario_id INT NOT NULL REFERENCES usuarios(id) ON DELETE CASCADE,
    clinica_id INT NOT NULL REFERENCES clinicas_imss(id) ON DELETE RESTRICT,
    especialidad VARCHAR(80) NOT NULL DEFAULT 'Medicina Familiar',
    turno VARCHAR(20) NOT NULL CHECK (turno IN ('Matutino', 'Vespertino')),
    consultorio VARCHAR(25) NOT NULL,
    medico_nombre VARCHAR(120) NOT NULL,
    fecha_cita DATE NOT NULL,
    hora_cita VARCHAR(10) NOT NULL,
    motivo TEXT,
    estatus VARCHAR(30) NOT NULL DEFAULT 'CONFIRMADA' CHECK (estatus IN ('CONFIRMADA', 'CANCELADA', 'COMPLETADA')),
    creada_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- Evita duplicar dos citas confirmadas en la misma clinica, turno, consultorio, fecha y hora
CREATE UNIQUE INDEX uq_citas_imss_horario_activo
    ON citas_imss (clinica_id, turno, consultorio, fecha_cita, hora_cita)
    WHERE estatus = 'CONFIRMADA';

-- 5. Documentos Subidos y Evaluacion de Calidad / Legibilidad
CREATE TABLE documentos_subidos (
    id SERIAL PRIMARY KEY,
    usuario_id INT NOT NULL REFERENCES usuarios(id) ON DELETE CASCADE,
    tramite_id INT REFERENCES tramites_usuario(id) ON DELETE SET NULL,
    tipo_documento VARCHAR(80) NOT NULL,
    nombre_archivo VARCHAR(255) NOT NULL,
    ruta_archivo TEXT NOT NULL,
    formato VARCHAR(20) NOT NULL,
    tamano_bytes BIGINT NOT NULL,
    ancho_px INT DEFAULT 0,
    alto_px INT DEFAULT 0,
    puntaje_calidad INT NOT NULL CHECK (puntaje_calidad BETWEEN 0 AND 100),
    nitidez_score NUMERIC(6,2) DEFAULT 0,
    brillo_score NUMERIC(6,2) DEFAULT 0,
    es_legible BOOLEAN NOT NULL DEFAULT FALSE,
    estado_validacion VARCHAR(30) NOT NULL,
    diagnostico_chatbot TEXT NOT NULL,
    sugerencias JSONB NOT NULL DEFAULT '[]'::jsonb,
    subido_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 6. Registro de Conexion / Sincronizacion con Portales Gubernamentales
CREATE TABLE conexiones_portales_gob (
    id SERIAL PRIMARY KEY,
    usuario_id INT REFERENCES usuarios(id) ON DELETE SET NULL,
    tramite_id INT REFERENCES tramites_usuario(id) ON DELETE SET NULL,
    portal_nombre VARCHAR(120) NOT NULL,
    url_oficial TEXT NOT NULL,
    metodo_conexion VARCHAR(60) NOT NULL,
    estado_http INT DEFAULT 0,
    latencia_ms INT DEFAULT 0,
    estado_conexion VARCHAR(40) NOT NULL,
    payload_resumen JSONB NOT NULL DEFAULT '{}'::jsonb,
    creado_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- Indices utiles para consultas rapidas
CREATE INDEX idx_citas_imss_fecha ON citas_imss (clinica_id, fecha_cita, turno, consultorio);
CREATE INDEX idx_docs_usuario ON documentos_subidos (usuario_id, subido_en DESC);
CREATE INDEX idx_tramites_usuario ON tramites_usuario (usuario_id, actualizado_en DESC);
