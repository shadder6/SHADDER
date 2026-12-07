@echo off
setlocal enabledelayedexpansion
title SHADDER Reloaded (v8.0) - Offline Pipeline Precompiler

echo ====================================================================
echo   SHADDER Reloaded (v8.0) - Offline Shader ^& Pipeline Precompiler
echo ====================================================================
echo.
echo   Pre-builds GTA 6 shader/pipeline blobs onto your SSD OUTSIDE the
echo   game so you get near-zero compile stutters while playing.
echo   - 100%% resumable (safe to press Ctrl+C and resume later)
echo   - Releases each pipeline after saving to keep RAM/VRAM low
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

REM Read DataDir from shadder-config.ini if customized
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

echo   Choose precompile mode:
echo     [1] Fast (Recommended) -- Used graphics + all compute pipelines
echo     [2] Full               -- Every listed pipeline (longest, zero in-game compiles)
echo.
set "MODE=1"
set /p "MODE=Enter 1 or 2 [default 1]: "
set "EXTRA_FLAGS=--used-only"
set "MODE_LABEL=Fast (Used + Compute)"
if "%MODE%"=="2" (
    set "EXTRA_FLAGS="
    set "MODE_LABEL=Full (All Listed Pipelines)"
)

REM Pick RAM-safe worker thread count automatically
set "JOBS=4"
for /f %%R in ('powershell -NoProfile -Command "$ram=[math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory/1GB); if($ram -ge 30){8}elseif($ram -ge 15){6}else{4}"') do set "JOBS=%%R"

echo.
echo   Engine : %ENGINE%
echo   Cache  : %CACHE%
echo   Data   : %DATA%
echo   Mode   : %MODE_LABEL%
echo   Threads: %JOBS% (auto-tuned for your RAM)
echo.
echo   Do not launch the game while this window is running.
echo ====================================================================
echo.

cd /d "%ROOT%\engine-v4"
set "LARP_CACHE_DIR=%CACHE%"
set "LARP_DATA_DIR=%DATA%"
set "LARP_DLSS_PATH=%ROOT%\engine-v4\dlss"
set "LARP_FSR_PATH=%ROOT%\engine-v4\fsr"
set "LARP_DLSS_PRESET=K"
set "LARP_SHARPEN_MODE=cas"
set "LARP_RT_FAST_TRACE=1"

"%ENGINE%" precompile %EXTRA_FLAGS% --jobs %JOBS%

echo.
echo ====================================================================
echo   PRECOMPILE FINISHED! You can now launch Shadder.exe normally.
echo ====================================================================
pause
