@echo off
chcp 65001 >nul
title Instalador - NWD to IFC Gabotoxic (Navisworks 2025 / 2026 / 2027)
color 0B

echo ====================================================================
echo   INSTALADOR OFICIAL - NWD to IFC Gabotoxic v1.0.0
echo   Compatible con Autodesk Navisworks Manage y Simulate 2025/2026/2027
echo ====================================================================
echo.

set "SRC_BUNDLE=%~dp0NWDToIFCGabotoxic.bundle"
if not exist "%SRC_BUNDLE%\PackageContents.xml" (
    set "SRC_BUNDLE=%~dp0dist\NWDToIFCGabotoxic.bundle"
)

if not exist "%SRC_BUNDLE%\PackageContents.xml" (
    color 0C
    echo [ERROR] No se encontro la carpeta NWDToIFCGabotoxic.bundle junto a este instalador.
    echo         Asegurate de DESCOMPRIMIR primero todo el archivo .ZIP antes de ejecutar este archivo.
    echo.
    pause
    exit /b 1
)

tasklist /FI "IMAGENAME eq Roamer.exe" 2>nul | find /I "Roamer.exe" >nul
if "%ERRORLEVEL%"=="0" (
    color 0E
    echo [AVISO] Autodesk Navisworks esta abierto en este momento.
    echo         Por favor cierra todas las ventanas de Navisworks y presiona una tecla para continuar...
    echo.
    pause
)

set "DEST_ROOT=%APPDATA%\Autodesk\ApplicationPlugins"
set "DEST_BUNDLE=%DEST_ROOT%\NWDToIFCGabotoxic.bundle"

if not exist "%DEST_ROOT%" (
    mkdir "%DEST_ROOT%"
)

echo [1/3] Eliminando version anterior (si existia)...
if exist "%DEST_BUNDLE%" (
    rmdir /S /Q "%DEST_BUNDLE%"
)

echo [2/3] Copiando paquete NWDToIFCGabotoxic.bundle (2025, 2026 y 2027)...
xcopy "%SRC_BUNDLE%" "%DEST_BUNDLE%\" /E /I /Y /Q >nul
if errorlevel 1 (
    color 0C
    echo [ERROR] No se pudo copiar el paquete. Verifica que Navisworks este cerrado.
    echo.
    pause
    exit /b 1
)

echo [3/3] Desbloqueando archivos DLL para evitar errores de carga en Windows...
powershell -NoProfile -ExecutionPolicy Bypass -Command "Get-ChildItem -Path '%DEST_BUNDLE%' -Recurse -File | Unblock-File -ErrorAction SilentlyContinue"

echo.
color 0A
echo ====================================================================
echo   INSTALACION COMPLETADA CON EXITO!
echo ====================================================================
echo.
echo   Ruta instalada:
echo   %DEST_BUNDLE%
echo.
echo   Ya puedes abrir Autodesk Navisworks 2025, 2026 o 2027.
echo   Veras la pestana "NWD to IFC Gabotoxic" en la cinta superior.
echo.
pause
