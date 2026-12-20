@echo off
cd /d "%~dp0"
echo This server uses HTTP. Rust cannot download maps from HTTP.
echo Use it only behind a correctly configured public HTTPS reverse proxy.
echo.
python round-online.py map
echo.
echo Map download server stopped. Press any key to close this window.
pause >nul
