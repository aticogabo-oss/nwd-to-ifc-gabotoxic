@echo off
chcp 65001 >nul
title Desinstalador - NWD to IFC Gabotoxic
color 0E

echo ====================================================================
echo   DESINSTALADOR - NWD to IFC Gabotoxic
echo ====================================================================
echo.

set "DEST_BUNDLE=%APPDATA%\Autodesk\ApplicationPlugins\NWDToIFCGabotoxic.bundle"

if not exist "%DEST_BUNDLE%" (
    echo El plugin no se encuentra instalado en:
    echo %DEST_BUNDLE%
    echo.
    pause
    exit /b 0
)

echo Asegurate de tener cerrado Autodesk Navisworks antes de continuar.
pause

rmdir /S /Q "%DEST_BUNDLE%"
if exist "%DEST_BUNDLE%" (
    color 0C
    echo [ERROR] No se pudo eliminar la carpeta. Cierra Navisworks e intenta nuevamente.
    pause
    exit /b 1
)

color 0A
echo.
echo Plugin NWD to IFC Gabotoxic desinstalado correctamente.
echo.
pause
