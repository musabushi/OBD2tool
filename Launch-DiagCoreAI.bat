@echo off
REM DiagCore AI Unified Launcher (Batch wrapper)
REM Delegates to the PowerShell launcher which handles paths correctly.

setlocal

set "REPO_ROOT=%~dp0"
set "PS_LAUNCHER=%REPO_ROOT%Launch-DiagCoreAI.ps1"

if not exist "%PS_LAUNCHER%" (
    echo ERROR: PowerShell launcher not found at %PS_LAUNCHER%
    exit /b 1
)

echo === DiagCore AI Unified Launcher (Batch wrapper) ===
echo Delegating to PowerShell launcher...
echo.

powershell -NoProfile -ExecutionPolicy Bypass -File "%PS_LAUNCHER%" %*

set "EXIT_CODE=%ERRORLEVEL%"

echo.
echo Application exited with code: %EXIT_CODE%
exit /b %EXIT_CODE%