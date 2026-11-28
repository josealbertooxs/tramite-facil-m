-- =====================================================================
-- TRAMITE FACIL MX — Datos Iniciales (Clinicas IMSS, Usuarios,
-- Tramites y Citas de Ejemplo para Consultar Disponibilidad)
-- =====================================================================

INSERT INTO clinicas_imss (clave_umf, nombre, direccion, delegacion_estado, codigo_postal_rango, turnos_disponibles, consultorios_total, telefono)
VALUES
('UMF-028', 'UMF No. 28 Gabriel Mancera', 'Calle Gabriel Mancera No. 800, Col. Del Valle, Benito Juarez', 'Ciudad de Mexico', '03100 - 03999', 'Matutino, Vespertino', 16, '55 5687 4020'),
('UMF-004', 'UMF No. 4 Doctor Luis Mendez', 'Av. Paseo de la Reforma No. 476, Col. Juarez, Cuauhtemoc', 'Ciudad de Mexico', '06000 - 06999', 'Matutino, Vespertino', 12, '55 5238 2700'),
('UMF-015', 'UMF No. 15 Ermita Iztapalapa', 'Calz. Ermita Iztapalapa No. 411, Col. Prado Churubusco', 'Ciudad de Mexico', '09000 - 09999', 'Matutino, Vespertino', 14, '55 5670 1188'),
('UMF-041', 'UMF No. 41 Naucalpan', 'Blvd. Manuel Avila Camacho No. 184, Naucalpan Centro', 'Estado de Mexico', '53000 - 54999', 'Matutino, Vespertino', 18, '55 5576 3340'),
('UMF-051', 'UMF No. 51 Guadalajara Centro', 'Av. Belisario Dominguez No. 1000, Col. Independencia', 'Jalisco', '44100 - 44999', 'Matutino, Vespertino', 20, '33 3618 9050'),
('UMF-033', 'UMF No. 33 Monterrey Centro', 'Av. Felix U. Gomez No. 210, Col. Obrera, Monterrey', 'Nuevo Leon', '64000 - 64999', 'Matutino, Vespertino', 15, '81 8342 1900');

-- Usuarios de prueba con clinica asignada, turno y consultorio
INSERT INTO usuarios (nombre_completo, curp, nss, email, telefono, codigo_postal, estado, clinica_asignada_id, turno_asignado, consultorio_asignado)
VALUES
('Maria Elena Hernandez Lopez', 'HELM920415MDFRRL09', '14920415821', 'maria.hernandez@ejemplo.mx', '55 4120 8890', '03100', 'Ciudad de Mexico', 1, 'Matutino', 'Consultorio 4'),
('Carlos Alberto Sanchez Perez', 'SAPC880922HMCZRA04', '28880922194', 'carlos.sanchez@ejemplo.mx', '55 3918 4412', '53000', 'Estado de Mexico', 4, 'Vespertino', 'Consultorio 7'),
('Ana Sofia Ramirez Torres', 'RATA010610MJCRNA02', '41010610337', 'ana.ramirez@ejemplo.mx', '33 2190 5541', '44100', 'Jalisco', 5, 'Matutino', 'Consultorio 2');

-- Tramites registrados
INSERT INTO tramites_usuario (folio_tramite, usuario_id, tramite_codigo, tramite_nombre, portal_destino, estatus, progreso_pct, notas)
VALUES
('TRM-2026-1001', 1, 'ine-renovacion', 'Renovar INE / Credencial para Votar', 'https://citas.ine.mx/', 'EN_REVISION_DOCUMENTAL', 50, 'Falta validar comprobante de domicilio legible'),
('TRM-2026-1002', 1, 'imss-cita', 'Cita Medica Familiar IMSS', 'https://citamedicadigital.imss.gob.mx/', 'COMPLETADO', 100, 'Cita asignada en UMF No. 28 Consultorio 4'),
('TRM-2026-1003', 2, 'acta-nacimiento', 'Acta de Nacimiento Certificada', 'https://www.gob.mx/ActaNacimiento', 'ENVIADO_A_PORTAL', 80, 'Paquete validado para consulta en RENAPO'),
('TRM-2026-1004', 3, 'beca-benito-juarez', 'Beca Bienestar Benito Juarez', 'https://www.becasbenitojuarez.gob.mx/', 'DOCUMENTOS_VALIDADOS', 75, 'CURP y constancia escolar verificadas');

-- Citas medicas iniciales para demostrar slots ocupados y disponibles (fechas proximas dinamicas respecto a CURRENT_DATE)
INSERT INTO citas_imss (folio, usuario_id, clinica_id, especialidad, turno, consultorio, medico_nombre, fecha_cita, hora_cita, motivo, estatus)
VALUES
('IMSS-2026-48101', 1, 1, 'Medicina Familiar', 'Matutino', 'Consultorio 4', 'Dra. Laura Mendoza Ruiz', CURRENT_DATE + 1, '08:30', 'Control general y renovacion de receta', 'CONFIRMADA'),
('IMSS-2026-48102', 1, 1, 'Medicina Familiar', 'Matutino', 'Consultorio 4', 'Dra. Laura Mendoza Ruiz', CURRENT_DATE + 1, '10:00', 'Revision de estudios de laboratorio', 'CONFIRMADA'),
('IMSS-2026-48103', 2, 4, 'Medicina Familiar', 'Vespertino', 'Consultorio 7', 'Dr. Javier Ortega Morales', CURRENT_DATE + 1, '15:30', 'Valoracion clinica de seguimiento', 'CONFIRMADA'),
('IMSS-2026-48104', 3, 5, 'Medicina Preventiva', 'Matutino', 'Consultorio 2', 'Dra. Patricia Vega Solis', CURRENT_DATE + 2, '09:00', 'Chequeo PrevenIMSS anual', 'CONFIRMADA');

-- Registro inicial de conexion con portales gubernamentales
INSERT INTO conexiones_portales_gob (usuario_id, tramite_id, portal_nombre, url_oficial, metodo_conexion, estado_http, latencia_ms, estado_conexion, payload_resumen)
VALUES
(1, 2, 'IMSS Cita Medica Digital', 'https://citamedicadigital.imss.gob.mx/', 'SINCRONIZACION_LOCAL_Y_VERIFICACION', 200, 185, 'EN_LINEA', '{"umf":"UMF-028","turno":"Matutino","consultorio":"Consultorio 4","nss":"14920415821"}'),
(2, 3, 'RENAPO Acta de Nacimiento', 'https://www.gob.mx/ActaNacimiento', 'PAQUETE_PREPARADO_PORTAL_OFICIAL', 200, 210, 'EN_LINEA', '{"curp":"SAPC880922HMCZRA04","estado":"Estado de Mexico"}');
