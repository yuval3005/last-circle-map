@echo off
setlocal
cd /d "%~dp0"
if not exist "maps\lastcircle-town-v1.map" (
    echo Native town map is missing.
    pause >nul
    exit /b 1
)
if not exist "carbon\data\LastCircleNativeTown.json" (
    echo Native town loot data is missing.
    pause >nul
    exit /b 1
)
set LAST_CIRCLE_ARENA_LAYOUT=native-town
RustDedicated.exe -batchmode ^
+server.port 28035 ^
+server.queryport 28036 ^
+server.levelurl "file:///%~dp0maps\lastcircle-town-v1.map" ^
+server.identity "last_circle_round_preview" ^
+server.hostname "Last Circle Native Town Preview" ^
+server.maxplayers 10 ^
+server.saveinterval 300
echo.
echo Preview server stopped. Press any key to close this window.
pause >nul
endlocal
