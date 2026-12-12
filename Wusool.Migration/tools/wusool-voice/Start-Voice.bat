@echo off
rem Wusool voice: Chatterbox, fully diacritized Standard Arabic. Rollback to the old engine: Start-Voice-OmniVoice.bat
setlocal
cd /d "%~dp0"
set "MIGRATION_ROOT=%~dp0..\.."
set "VOICE_PYTHON=%MIGRATION_ROOT%\.runtime\chatterbox\venv\Scripts\python.exe"
if not defined WUSOOL_OMNIVOICE_PORT set "WUSOOL_OMNIVOICE_PORT=18793"
if not exist "%VOICE_PYTHON%" (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-Chatterbox.ps1"
  if errorlevel 1 exit /b 1
)
set "PYTHONIOENCODING=utf-8"
"%VOICE_PYTHON%" -m uvicorn server:app --host 127.0.0.1 --port %WUSOOL_OMNIVOICE_PORT%
endlocal
