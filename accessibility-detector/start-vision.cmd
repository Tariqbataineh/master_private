@echo off
pushd "%~dp0"
".venv\Scripts\python.exe" -B vision_service.py
if errorlevel 1 pause
popd
