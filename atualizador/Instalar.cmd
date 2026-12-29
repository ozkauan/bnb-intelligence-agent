@echo off
setlocal
cd /d "%~dp0"
if not exist Agent.cs (
  echo Extraia o ZIP dentro da pasta que contem Agent.cs e BNB-Intelligence.exe.
  pause
  exit /b 1
)
if not exist iniciar.cmd (
  echo iniciar.cmd nao encontrado. Instalacao cancelada.
  pause
  exit /b 1
)
if not exist iniciar-antes-do-updater.cmd copy /y iniciar.cmd iniciar-antes-do-updater.cmd >nul
if errorlevel 1 exit /b 1
copy /y novo-iniciar.cmd iniciar.cmd >nul
if errorlevel 1 exit /b 1
echo Atualizador instalado. Seus dados e Agent.cs nao foram alterados.
echo Para ativar o canal online, use Configurar-canal.cmd apos preparar o repositorio.
echo Continue abrindo o mesmo BNB-Intelligence.exe.
pause
