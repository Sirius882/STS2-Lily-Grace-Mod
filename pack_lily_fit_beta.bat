@echo off
chcp 65001 >nul
setlocal EnableExtensions DisableDelayedExpansion

echo ============================================
echo   Lily Beta Mod Pack Script (fit_beta)
echo ============================================

set "PROJ=%~dp0"
if "%PROJ:~-1%"=="\" set "PROJ=%PROJ:~0,-1%"
set "ROOT=%PROJ%\..\.."
set "GODOT=%ROOT%\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64.exe"

if not exist "%GODOT%" (
    echo [ERROR] Godot executable not found: %GODOT%
    exit /b 1
)

call "%PROJ%\build_lily_fit_beta.bat" %*
if errorlevel 1 exit /b 1

if defined STS2_BETA_MODS_DIR (
    set "MODS_DIR=%STS2_BETA_MODS_DIR%"
) else (
    if defined STS2_MODS_DIR (
        set "MODS_DIR=%STS2_MODS_DIR%"
    ) else (
        set "MODS_DIR=F:\SteamLibrary\steamapps\common\Slay the Spire 2\mods"
    )
)
set "TARGET=%MODS_DIR%\Lily"

echo [1/3] Packing Spine binary skeleton (lily.skel)...
set "SPINE_JSON=%PROJ%\lily\animations\lily\lily.spine-json"
set "SPINE_SKEL=%PROJ%\lily\animations\lily\lily.skel"
set "SPINE_PACK=%PROJ%\tools\visuals\pack_spine_binary.py"
if exist "%SPINE_JSON%" if exist "%SPINE_PACK%" (
    where python >nul 2>nul
    if not errorlevel 1 (
        python -B -c "import os,subprocess,sys; j,s,p=sys.argv[1:]; need=(not os.path.exists(s)) or os.path.getmtime(s)<max(os.path.getmtime(j),os.path.getmtime(p)); sys.exit(subprocess.call([sys.executable,'-B',p,j,s]) if need else 0)" "%SPINE_JSON%" "%SPINE_SKEL%" "%SPINE_PACK%"
        if errorlevel 1 (
            echo [ERROR] Spine binary packing failed!
            exit /b 1
        )
    ) else (
        if not exist "%SPINE_SKEL%" (
            echo [ERROR] Python is required to generate missing %SPINE_SKEL%.
            exit /b 1
        )
    )
)
if not exist "%SPINE_SKEL%" (
    echo [ERROR] Spine binary skeleton not found: %SPINE_SKEL%
    exit /b 1
)

echo [2/3] Importing and exporting PCK with Godot...
"%GODOT%" --headless --path "%PROJ%" --import --quit
"%GODOT%" --headless --path "%PROJ%" --export-pack "Windows Desktop" "%PROJ%\lily.pck"
if errorlevel 1 (
    echo [ERROR] Godot PCK export failed!
    exit /b 1
)

echo [3/3] Deploying PCK to %TARGET%...
copy /Y "%PROJ%\lily.pck" "%TARGET%\lily.pck" >nul
echo [OK] Pack and deploy succeeded.
exit /b 0
