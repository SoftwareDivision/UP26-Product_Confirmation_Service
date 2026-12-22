@echo off
setlocal

:: === CONFIGURATION ===
set "SERVICE_NAME=Haldiram_Data_Service"
set "SERVICE_EXE=Haldiram_Data_Service.exe"
set "INSTALL_DIR=%~dp0"  :: this makes it use the same folder where this script resides
set "INSTALL_DIR=%INSTALL_DIR:~0,-1%"  :: remove trailing backslash if needed

echo Service Name     : %SERVICE_NAME%
echo Install Location : %INSTALL_DIR%

:: === Check if service exists ===
sc query "%SERVICE_NAME%" >nul 2>&1
if %errorlevel%==0 (
    echo 🔄 Service "%SERVICE_NAME%" already exists. Updating .exe...

    sc stop "%SERVICE_NAME%" >nul
    timeout /t 2 >nul

    copy /Y "%~dp0%SERVICE_EXE%" "%INSTALL_DIR%\" >nul
    echo ✅ .exe updated.

    sc start "%SERVICE_NAME%"
    echo ✅ Service restarted.
) else (
    echo 🆕 Installing new service...

    sc create "%SERVICE_NAME%" binPath= "\"%INSTALL_DIR%\%SERVICE_EXE%\"" start= auto
    sc start "%SERVICE_NAME%"
    echo ✅ Service installed and started.
)

endlocal
pause
