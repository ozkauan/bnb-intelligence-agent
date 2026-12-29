@echo off
cd /d "%~dp0"
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Atualizador.ps1" -Rollback
if errorlevel 1 pause
