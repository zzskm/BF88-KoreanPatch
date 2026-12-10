@echo off
chcp 65001 >nul
cd /d "%~dp0"
python tools\extract_worksheet.py %*
echo.
pause
