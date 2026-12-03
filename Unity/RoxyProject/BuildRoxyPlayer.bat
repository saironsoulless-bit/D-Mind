@echo off
setlocal

rem ---- Unity executable path - adjust if needed ----
set "UNITY_EXE=C:\Program Files\Unity\Hub\Editor\2022.3.15f1\Editor\Unity.exe"

rem Project folder
set "PROJECT_PATH=C:\SAIRON\Unity\RoxyProject"

rem Check if Unity exists
if not exist "%UNITY_EXE%" (
    echo [ERROR] Unity executable not found at "%UNITY_EXE%"
    echo Please edit this batch file and set the correct path to your Unity.exe
    pause
    exit /b 1
)

echo [INFO] Building RoxyPlayer.exe...
"%UNITY_EXE%" -batchmode -projectPath "%PROJECT_PATH%" -executeMethod BuildScript.PerformBuild -quit -logFile "%PROJECT_PATH%\Build.log"

if errorlevel 1 (
    echo [ERROR] Build failed. Check %PROJECT_PATH%\Build.log for details.
) else (
    echo [SUCCESS] Build completed. Check %PROJECT_PATH%\Build\RoxyPlayer.exe
)

pause