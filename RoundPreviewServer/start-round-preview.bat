@echo off
setlocal
cd /d "%~dp0"

RustDedicated.exe -batchmode ^
+server.port 28035 ^
+server.queryport 28036 ^
+server.levelurl "file:///%~dp0maps\lastcircle-preview.map" ^
+server.identity "last_circle_round_preview" ^
+server.hostname "Last Circle Round Map Preview" ^
+server.maxplayers 10 ^
+server.saveinterval 300

echo.
echo Preview server stopped. Press any key to close this window.
pause >nul
endlocal
