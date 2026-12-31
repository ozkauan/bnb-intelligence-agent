@echo off
setlocal
cd /d "%~dp0"
if /i "%~1"=="teste" (
  powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Atualizador.ps1" -Teste
) else (
  powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Atualizador.ps1"
)
if errorlevel 1 pause
