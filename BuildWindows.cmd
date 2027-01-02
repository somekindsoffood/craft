@echo off
setlocal
rem Fixed Unity 2022 workspace. Reuse its Library and replace the same Windows player.
set "EDITOR=C:\Program Files\Unity\Hub\Editor\2022.3.62f3c1\Editor\Unity.exe"
set "BUILD=%~dp0Builds\Win-7207ba9"
set "PROJECT=%BUILD%\Project"
set "PLAYER=%BUILD%\Player\Craft.exe"
set "LOG=%BUILD%\BuildWindows.log"

if not exist "%EDITOR%" (
    echo Unity Editor not found at "%EDITOR%"
    exit /b 1
)
if not exist "%PROJECT%\Assets\Editor\PlayBuild.cs" (
    echo Fixed Craft project not found at "%PROJECT%"
    exit /b 1
)
if exist "%PROJECT%\Temp\UnityLockfile" (
    echo Craft is open. In that editor use Tools / Craft / Build Windows.
    exit /b 1
)
echo Building "%PROJECT%"
start "" /wait "%EDITOR%" -batchmode -quit -projectPath "%PROJECT%" -buildTarget Win64 -executeMethod PlayBuild.Run -logFile "%LOG%"
if errorlevel 1 goto failed
if not exist "%PLAYER%" goto failed
findstr /C:"PlayBuild: Succeeded errors=0" "%LOG%" >nul
if errorlevel 1 goto failed
echo Build complete: "%PLAYER%"
exit /b 0

:failed
echo Build failed. See "%LOG%"
if exist "%LOG%" findstr /I /C:"error CS" /C:"No valid Unity Editor license" /C:"PlayBuild:" "%LOG%"
if /I not "%~1"=="--quiet" pause
exit /b 1
