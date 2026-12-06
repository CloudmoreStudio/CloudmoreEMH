@echo off
setlocal
cd /d "%~dp0"

echo [CloudmoreEMH] Removing the Windows download block mark...
powershell -NoProfile -ExecutionPolicy Bypass -Command "Get-ChildItem -LiteralPath '%~dp0' -Recurse -File -ErrorAction SilentlyContinue | Unblock-File -ErrorAction SilentlyContinue"
echo [CloudmoreEMH] Starting for diagnostics...
start "" "%~dp0CloudmoreEMH.exe"
timeout /t 8 /nobreak >nul
echo.
echo ===== Startup log =====
if exist "%LOCALAPPDATA%\CloudmoreEMH\startup.log" (
    type "%LOCALAPPDATA%\CloudmoreEMH\startup.log"
) else (
    echo startup.log was not found. The process may have been blocked before .NET started.
)
echo.
echo ===== Crash logs =====
if exist "%LOCALAPPDATA%\CloudmoreEMH\Logs" (
    dir /b "%LOCALAPPDATA%\CloudmoreEMH\Logs"
) else (
    echo No crash log folder.
)
echo.
pause
