@echo off
chcp 65001 >nul
title TramiteFacil MX — Inicio de PostgreSQL 19 y Servidor Web
set "PG_BIN=C:\Users\Joalonss\Desktop\pgsql\bin"
set "PG_DATA=C:\Users\Joalonss\Desktop\pgsql\data"
set "PG_LOG=C:\Users\Joalonss\Desktop\pgsql\postgresql.log"
set "APP_DIR=%~dp0"

echo ==============================================================
echo   TRAMITE FACIL MX — Iniciando PostgreSQL 19 + Sitio Web
echo ==============================================================

"%PG_BIN%\pg_isready.exe" -h 127.0.0.1 -p 5432 >nul 2>&1
if errorlevel 1 (
    echo [1/3] Iniciando servidor PostgreSQL en Desktop\pgsql\data...
    "%PG_BIN%\pg_ctl.exe" -D "%PG_DATA%" -l "%PG_LOG%" -o "-p 5432 -h 127.0.0.1" start
) else (
    echo [1/3] PostgreSQL 19 ya esta activo en 127.0.0.1:5432.
)

tasklist /FI "IMAGENAME eq TramiteFacilServer.exe" 2>NUL | find /I "TramiteFacilServer.exe" >NUL
if errorlevel 1 (
    echo [2/3] Iniciando servidor web TramiteFacilServer.exe en http://localhost:8080/...
    start "TramiteFacil MX - Servidor Web" "%APP_DIR%server\TramiteFacilServer.exe"
    timeout /t 2 /nobreak >nul
) else (
    echo [2/3] El servidor web ya esta activo en http://localhost:8080/.
)

echo [3/3] Abriendo sitio web en tu navegador...
start "" "http://localhost:8080/"
echo.
echo Listo! Base de datos alojada en: %PG_DATA%
echo Documentos subidos alojados en: %APP_DIR%uploads
pause
