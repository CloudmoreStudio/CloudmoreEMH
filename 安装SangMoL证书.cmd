@echo off
setlocal
cd /d "%~dp0"
if not exist "%~dp0Assets\Certificate\SangMoL-CodeSigning.cer" (
    echo [CloudmoreEMH] Certificate file not found.
    pause
    exit /b 1
)
echo [CloudmoreEMH] Trusting publisher SangMoL for the current user...
certutil -user -addstore -f Root "%~dp0Assets\Certificate\SangMoL-CodeSigning.cer"
certutil -user -addstore -f TrustedPublisher "%~dp0Assets\Certificate\SangMoL-CodeSigning.cer"
echo.
echo Done. Publisher: SangMoL
pause
