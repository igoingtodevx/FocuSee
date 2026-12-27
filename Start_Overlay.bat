@echo off
cd /d "%~dp0"
if exist "publish\AdhdFocusOverlay.exe" (
    start "" "publish\AdhdFocusOverlay.exe"
    exit
) else (
    echo [INFO] EXE wurde noch nicht erstellt. Starte Build...
    call build.bat
    if exist "publish\AdhdFocusOverlay.exe" (
        start "" "publish\AdhdFocusOverlay.exe"
    )
)
