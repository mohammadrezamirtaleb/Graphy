@echo off
setlocal
set "GRAPHY_ROOT=%~dp0"
set "GRAPHY_EXE=%GRAPHY_ROOT%src\Pf.App\bin\Release\net10.0-windows\Pf.App.exe"

if exist "%GRAPHY_EXE%" goto launch

echo Building Graphy for the first run...
set "GRAPHY_DOTNET=dotnet"
if exist "%USERPROFILE%\.dotnet\dotnet.exe" set "GRAPHY_DOTNET=%USERPROFILE%\.dotnet\dotnet.exe"
"%GRAPHY_DOTNET%" --version >nul 2>&1
if errorlevel 1 goto missing_sdk

"%GRAPHY_DOTNET%" build "%GRAPHY_ROOT%src\Pf.App\Pf.App.csproj" --configuration Release --nologo
if errorlevel 1 goto build_failed
if not exist "%GRAPHY_EXE%" goto build_failed

:launch
start "" /d "%GRAPHY_ROOT%" "%GRAPHY_EXE%"
if errorlevel 1 goto launch_failed
exit /b 0

:missing_sdk
echo.
echo Graphy needs the .NET 10 SDK for its first build.
echo Install the SDK, then run this launcher again.
goto failed

:build_failed
echo.
echo Graphy could not be built. Review the error messages above.
goto failed

:launch_failed
echo.
echo Graphy could not be started.

:failed
pause
exit /b 1
