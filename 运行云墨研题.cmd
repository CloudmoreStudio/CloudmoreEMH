@echo off
setlocal
cd /d "%~dp0"
set "APP=%~dp0publish\CloudmoreEMH.exe"
set "APPDIR=%~dp0publish"
if exist "%~dp0CloudmoreEMH-v1.0.2-win-x64\CloudmoreEMH.exe" (
    set "APP=%~dp0CloudmoreEMH-v1.0.2-win-x64\CloudmoreEMH.exe"
    set "APPDIR=%~dp0CloudmoreEMH-v1.0.2-win-x64"
)
if not exist "%APP%" (
    echo [CloudmoreEMH] App not found. Build/publish it first.
    pause
    exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -Command "Get-ChildItem -LiteralPath '%APPDIR%' -Recurse -File -ErrorAction SilentlyContinue | Unblock-File -ErrorAction SilentlyContinue"
start "" "%APP%"
