@echo off
echo ====================================================
echo  FocuSee - Build Single-File EXE (.NET 8)
echo ====================================================
echo.

dotnet --version >nul 2>&1
if %errorlevel% neq 0 (
    echo [FEHLER] .NET SDK wurde nicht gefunden.
    echo Bitte installiere das .NET 8 SDK: https://dotnet.microsoft.com/download
    pause
    exit /b 1
)

echo Kompiliere eigenstaendige Single-File EXE fuer Windows 64-Bit...
dotnet publish AdhdFocusOverlay/AdhdFocusOverlay.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o ./publish

if %errorlevel% equ 0 (
    echo.
    echo ====================================================
    echo  ERFOLGREICH! Fertige EXE liegt im Ordner: ./publish/
    echo  Datei: AdhdFocusOverlay.exe
    echo ====================================================
) else (
    echo.
    echo [FEHLER] Build fehlgeschlagen.
)

pause