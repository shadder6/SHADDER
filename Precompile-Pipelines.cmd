@echo off
setlocal enabledelayedexpansion
title SHADDER v6.5 - Offline Pipeline Precompiler

echo ====================================================================
echo   SHADDER v6.5 - Offline Shader ^& Pipeline Precompiler
echo ====================================================================
echo.
echo   This pre-builds all GTA 6 shader/pipeline blobs onto your SSD
echo   OUTSIDE the game so you get near-zero compile stutters in play.
echo   - 100%% resumable (safe to close and resume later)
echo   - Keeps RAM/VRAM low by releasing each pipeline after saving
echo.

set "ROOT=%~dp0"
if "%ROOT:~-1%"=="\" set "ROOT=%ROOT:~0,-1%"
set "ENGINE=%ROOT%\engine-v4\shadder-v4-engine.exe"
set "CACHE=%ROOT%\cache-v4"
set "DATA=%ROOT%\data"

if not exist "%ENGINE%" (
    echo [ERROR] Could not find engine at:
    echo   "%ENGINE%"
    echo.
    echo Place this script in the SAME folder as Shadder.exe and run it again!
    pause
    exit /b 1
)

REM Read DataDir from shadder-config.ini if the user customized it
if exist "%ROOT%\shadder-config.ini" (
    for /f "usebackq tokens=1,* delims==" %%A in ("%ROOT%\shadder-config.ini") do (
        if /i "%%A"=="DataDir" if not "%%B"=="" set "DATA=%%B"
    )
)

if not exist "%CACHE%\pipelines\created-pipelines.bin" (
    echo [INFO] Pipeline list not found yet:
    echo   "%CACHE%\pipelines\created-pipelines.bin"
    echo.
    echo Launch the game ONCE via Shadder.exe until you reach the title
    echo screen, close the game, and then run this script again!
    echo.
    pause
    exit /b 1
)

REM Pick RAM-safe worker thread count automatically
set "JOBS=4"
for /f %%R in ('powershell -NoProfile -Command "$ram=[math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory/1GB); if($ram -ge 30){8}elseif($ram -ge 15){6}else{4}"') do set "JOBS=%%R"

echo   Engine : %ENGINE%
echo   Cache  : %CACHE%
echo   Data   : %DATA%
echo   Threads: %JOBS% (auto-tuned for your RAM)
echo.
echo   Starting precompile... (First full run takes ~15-40 mins;
echo   subsequent runs finish in seconds. Do not launch the game
echo   while this window is running.)
echo ====================================================================
echo.

cd /d "%ROOT%\engine-v4"
set "LARP_CACHE_DIR=%CACHE%"
set "LARP_DATA_DIR=%DATA%"
set "LARP_DLSS_PATH=%ROOT%\engine-v4\dlss"
set "LARP_FSR_PATH=%ROOT%\engine-v4\fsr"
set "LARP_DLSS_PRESET=K"
set "LARP_SHARPEN_MODE=cas"
set "LARP_ALIAS_SHARE=1"
set "LARP_RT_FAST_TRACE=1"
set "LARP_FILLED_LEVELS=1"
set "LARP_DRIVER_CACHE_TRIM=1"

"%ENGINE%" precompile --jobs %JOBS%

echo.
echo ====================================================================
echo   PRECOMPILE FINISHED! You can now launch Shadder.exe normally.
echo ====================================================================
pause
