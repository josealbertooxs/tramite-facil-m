@echo off
chcp 65001 >nul
title TramiteFacil MX — Detener Servicios
set "PG_BIN=C:\Users\Joalonss\Desktop\pgsql\bin"
set "PG_DATA=C:\Users\Joalonss\Desktop\pgsql\data"

echo Deteniendo servidor web TramiteFacilServer.exe...
taskkill /F /IM TramiteFacilServer.exe >nul 2>&1

echo Deteniendo PostgreSQL 19 de forma segura...
"%PG_BIN%\pg_ctl.exe" -D "%PG_DATA%" stop -m fast

echo Todo detenido correctamente.
pause
