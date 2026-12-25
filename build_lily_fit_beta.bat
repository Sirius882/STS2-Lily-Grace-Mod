@echo off
chcp 65001 >nul
setlocal EnableExtensions DisableDelayedExpansion

echo ============================================
echo   Lily Beta Mod Build Script (fit_beta)
echo ============================================

set "PROJ=%~dp0"
if "%PROJ:~-1%"=="\" set "PROJ=%PROJ:~0,-1%"

set "LILY_BRANCH="
for /f "delims=" %%B in ('git -C "%PROJ%" branch --show-current 2^>nul') do set "LILY_BRANCH=%%B"
if not "%LILY_BRANCH%"=="fit_beta" (
    echo [ERROR] build_lily_fit_beta.bat requires the fit_beta branch.
    echo Run: git -C "%PROJ%" switch fit_beta
    exit /b 1
)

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

rem Refresh the ending's source check when the Lily version changes.
if exist "%PROJ%\tools\visuals\lily_openbone\authoring\atelier\population.py" (
    where python >nul 2>nul && python -B -X utf8 "%PROJ%\tools\visuals\lily_openbone\authoring\atelier\population.py"
)

if not defined STS2_DLL set "STS2_DLL=F:\SteamLibrary\steamapps\common\Slay the Spire 2\data_sts2_windows_x86_64\sts2.dll"

echo [1/2] Building Lily DLL (dotnet build -c Debug)...
pushd "%PROJ%"
dotnet build -c Debug --ignore-failed-sources %*
set "BUILD_EXIT=%ERRORLEVEL%"
popd
if not "%BUILD_EXIT%"=="0" (
    echo [ERROR] Lily DLL build failed!
    exit /b 1
)

set "DLL=%PROJ%\.godot\mono\temp\bin\Debug\lily.dll"
set "JSON=%PROJ%\lily.json"
set "ATLAS=%PROJ%\lily_atlas.html"
set "ATLAS_PACK=%PROJ%\tools\pack_lily_atlas.py"
if not exist "%DLL%" (
    echo [ERROR] Built DLL not found: %DLL%
    exit /b 1
)

if exist "%ATLAS_PACK%" (
    where python >nul 2>nul
    if not errorlevel 1 (
        python "%ATLAS_PACK%" --if-source-present
        if errorlevel 1 (
            echo [ERROR] Lily Atlas HTML packing failed!
            exit /b 1
        )
    )
)
if not exist "%ATLAS%" (
    echo [ERROR] Lily Atlas HTML not found: %ATLAS%
    exit /b 1
)

echo [2/2] Deploying DLL, manifest, and Atlas HTML to %TARGET%...
if not exist "%TARGET%" mkdir "%TARGET%"
copy /Y "%DLL%" "%TARGET%\lily.dll" >nul
copy /Y "%JSON%" "%TARGET%\lily.json" >nul
copy /Y "%ATLAS%" "%TARGET%\lily_atlas.html" >nul
echo [OK] Build and deploy succeeded.
exit /b 0
