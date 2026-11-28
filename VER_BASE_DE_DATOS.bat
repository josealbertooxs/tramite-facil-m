@echo off
chcp 65001 >nul
title PostgreSQL 19 — Inspector de Tablas (tramites_mx)
set "PG_BIN=C:\Users\Joalonss\Desktop\pgsql\bin"
set "PGCLIENTENCODING=UTF8"

"%PG_BIN%\pg_isready.exe" -h 127.0.0.1 -p 5432 >nul 2>&1
if errorlevel 1 (
    echo PostgreSQL estaba detenido. Iniciando instancia del Escritorio...
    "%PG_BIN%\pg_ctl.exe" -D "C:\Users\Joalonss\Desktop\pgsql\data" -l "C:\Users\Joalonss\Desktop\pgsql\postgresql.log" -o "-p 5432 -h 127.0.0.1" start
)

echo ====================================================================
echo   BASE DE DATOS POSTGRESQL 19 (Desktop\pgsql\data\tramites_mx)
echo ====================================================================
"%PG_BIN%\psql.exe" -h 127.0.0.1 -p 5432 -U postgres -d tramites_mx -c "\dt" -c "SELECT id, nombre_completo, curp, nss, turno_asignado, consultorio_asignado FROM usuarios ORDER BY id;" -c "SELECT folio, especialidad, turno, consultorio, fecha_cita, hora_cita, estatus FROM citas_imss ORDER BY id DESC LIMIT 10;" -c "SELECT id, tipo_documento, nombre_archivo, formato, puntaje_calidad, es_legible, estado_validacion FROM documentos_subidos ORDER BY id DESC LIMIT 10;" -c "SELECT id, portal_nombre, estado_http, latencia_ms, estado_conexion FROM conexiones_portales_gob ORDER BY id DESC LIMIT 10;"

echo.
echo Abriendo consola interactiva psql (escribe \q para salir)...
"%PG_BIN%\psql.exe" -h 127.0.0.1 -p 5432 -U postgres -d tramites_mx
