@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo Visitor screen: http://localhost:8780/visit
python server.py --open
pause
