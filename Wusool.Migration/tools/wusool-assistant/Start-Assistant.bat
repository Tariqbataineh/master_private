@echo off
setlocal
cd /d "%~dp0"
rem Wusool AI assistant service (loopback only). Model inference requires the CUDA speech environment.
set "STT_PY=%~dp0..\..\.runtime\wusool-stt\Scripts\python.exe"
if not defined WUSOOL_ASSISTANT_PORT set "WUSOOL_ASSISTANT_PORT=8794"
if not exist "%STT_PY%" (
  echo The Wusool CUDA speech environment is missing.
  exit /b 1
)
if not defined WUSOOL_STT_DEVICE set "WUSOOL_STT_DEVICE=cuda"
if not defined WUSOOL_STT_COMPUTE set "WUSOOL_STT_COMPUTE=int8_float16"
if not defined WUSOOL_STT_BEAM set "WUSOOL_STT_BEAM=1"
if not defined WUSOOL_LLM_CTX set "WUSOOL_LLM_CTX=8192"
"%STT_PY%" -B -u server.py --port %WUSOOL_ASSISTANT_PORT%
set "ASSISTANT_EXIT=%ERRORLEVEL%"
exit /b %ASSISTANT_EXIT%
endlocal
