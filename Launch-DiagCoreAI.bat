@echo off
REM DiagCore AI Unified Launcher (Batch wrapper)
REM Launches the DiagCore AI application with the required x86 J2534 host.

setlocal enabledelayedexpansion

set "REPO_ROOT=%~dp0"
set "CONFIGURATION=Release"
set "TARGET_FRAMEWORK=net10.0"

set "APP_EXE=%REPO_ROOT%src\AudiAI.App\bin\%CONFIGURATION%\%TARGET_FRAMEWORK%-windows10.0.19041.0\AudiAI.App.exe"
set "HOST_EXE=%REPO_ROOT%artifacts\j2534host\AudiAI.J2534Host.exe"
set "USER_HOST_EXE=%LOCALAPPDATA%\AudiAIDiagnostic\j2534host\AudiAI.J2534Host.exe"

echo === DiagCore AI Unified Launcher ===
echo Repository: %REPO_ROOT%
echo Configuration: %CONFIGURATION%

REM Verify application executable
if not exist "%APP_EXE%" (
    echo Building application...
    dotnet publish "%REPO_ROOT%src\AudiAI.App\AudiAI.App.csproj" -c %CONFIGURATION% -f %TARGET_FRAMEWORK% --self-contained false -o "%~dpAPP_EXE%" /p:PublishSingleFile=false
    if not exist "%APP_EXE%" (
        echo ERROR: Failed to build application executable
        exit /b 1
    )
)
echo [OK] Application: %APP_EXE%

REM Verify J2534 host executable
set "HOST_EXE_RESOLVED="
if exist "%HOST_EXE%" (
    set "HOST_EXE_RESOLVED=%HOST_EXE%"
    echo [OK] J2534 Host (repo artifacts): %HOST_EXE%
) else if exist "%USER_HOST_EXE%" (
    set "HOST_EXE_RESOLVED=%USER_HOST_EXE%"
    echo [OK] J2534 Host (user install): %USER_HOST_EXE%
) else (
    echo Building J2534 host (x86 self-contained single-file)...
    dotnet publish "%REPO_ROOT%src\AudiAI.J2534Host\AudiAI.J2534Host.csproj" -c %CONFIGURATION% -r win-x86 --self-contained true -p:PublishSingleFile=true -o "%~dpHOST_EXE%"
    if exist "%HOST_EXE%" (
        set "HOST_EXE_RESOLVED=%HOST_EXE%"
        echo [OK] J2534 Host built: %HOST_EXE%
    ) else (
        echo ERROR: Failed to build J2534 host executable
        exit /b 1
    )
)

REM Set environment variable for J2534 host resolution
set "AUDIAI_J2534_HOST_EXE=%HOST_EXE_RESOLVED%"

echo.
echo Launching DiagCore AI...
echo   App: %APP_EXE%
echo   J2534 Host: %HOST_EXE_RESOLVED%
echo.

"%APP_EXE%" %*
set "EXIT_CODE=%ERRORLEVEL%"

echo.
echo Application exited with code: %EXIT_CODE%
exit /b %EXIT_CODE%