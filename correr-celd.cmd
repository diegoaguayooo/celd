@echo off
REM Doble clic para levantar CELD en Windows (PostgreSQL + API + web).
REM Detalles: docs\correr-local.md
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\run-local.ps1" %*
pause
