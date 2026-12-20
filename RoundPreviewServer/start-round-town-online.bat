@echo off
cd /d "%~dp0"
python round-online.py server --town
echo.
echo Preview server stopped. Press any key to close this window.
pause >nul
