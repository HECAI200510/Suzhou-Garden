@echo off
setlocal
set "project=%~dp0RecoveredGarden\ExportedProject"
set "editor=%ProgramFiles%\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe"
if not exist "%project%\Assets\Scenes\level0.unity" (
    echo The scene was not found. Keep this launcher next to RecoveredGarden.
    pause
    exit /b 1
)
if not exist "%editor%" (
    echo Open Unity Hub and select the project folder below with Unity 2022.3.62f3.
    echo "%project%"
    pause
    exit /b 1
)
start "" "%editor%" -projectPath "%project%"
endlocal
