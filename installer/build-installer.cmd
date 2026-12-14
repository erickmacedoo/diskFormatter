@echo off
setlocal enabledelayedexpansion

set "SCRIPT_DIR=%~dp0"
set "ROOT_DIR=%SCRIPT_DIR%.."
set "DOTNET_CMD=dotnet"

where dotnet >nul 2>nul
if errorlevel 1 (
    if exist "C:\Program Files\dotnet\dotnet.exe" (
        set "DOTNET_CMD=C:\Program Files\dotnet\dotnet.exe"
    ) else (
        echo [ERRO] .NET SDK nao encontrado. Instale o .NET SDK 8+ para compilar.
        exit /b 1
    )
)

echo [1/4] Restaurando dependencias...
"%DOTNET_CMD%" restore "%ROOT_DIR%\DiskFormatter.sln"
if errorlevel 1 exit /b 1

echo [2/4] Executando testes unitarios em Release...
"%DOTNET_CMD%" test "%ROOT_DIR%\tests\DiskFormatter.Tests\DiskFormatter.Tests.csproj" -c Release --no-restore
if errorlevel 1 exit /b 1

echo [3/4] Compilando aplicacao em Release...
"%DOTNET_CMD%" build "%ROOT_DIR%\src\DiskFormatter.UI\DiskFormatter.UI.csproj" -c Release --no-restore
if errorlevel 1 exit /b 1

set "ISCC_CMD="
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC_CMD=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not defined ISCC_CMD if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC_CMD=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if not defined ISCC_CMD if exist "%LocalAppData%\Programs\Inno Setup 6\ISCC.exe" set "ISCC_CMD=%LocalAppData%\Programs\Inno Setup 6\ISCC.exe"
if not defined ISCC_CMD (
    for /f "delims=" %%i in ('where iscc 2^>nul') do set "ISCC_CMD=%%i"
)

if not defined ISCC_CMD (
    echo [ERRO] Inno Setup 6 (ISCC.exe) nao encontrado. Instale com: winget install --id JRSoftware.InnoSetup --exact
    exit /b 1
)

echo [4/4] Gerando instalador .exe via Inno Setup...
"%ISCC_CMD%" "%SCRIPT_DIR%DiskFormatter.iss"
if errorlevel 1 exit /b 1

echo.
echo [OK] Instalador gerado em: %SCRIPT_DIR%output\DiskFormatter-Setup-0.1.0.exe
endlocal
