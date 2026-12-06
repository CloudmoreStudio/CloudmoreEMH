@echo off
setlocal
cd /d "%~dp0"

if not exist "%~dp0CloudmoreEMH.exe" (
    echo [CloudmoreEMH] CloudmoreEMH.exe was not found.
    echo Please extract the whole zip archive into a normal folder first.
    pause
    exit /b 1
)
if not exist "%~dp0Microsoft.UI.Xaml.dll" (
    echo [CloudmoreEMH] Runtime files are missing.
    echo Please extract ALL files from the zip into the same folder.
    pause
    exit /b 1
)

echo [CloudmoreEMH] Removing the Windows download block mark...
powershell -NoProfile -ExecutionPolicy Bypass -Command "Get-ChildItem -LiteralPath '%~dp0' -Recurse -File -ErrorAction SilentlyContinue | Unblock-File -ErrorAction SilentlyContinue"

echo [CloudmoreEMH] Starting...
start "" "%~dp0CloudmoreEMH.exe"
exit /b 0
