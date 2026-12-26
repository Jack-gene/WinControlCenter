@echo off
rem Builds bin\ControlCenter.exe. Needs a .NET SDK (8 or later), on PATH or in .tools\dotnet.
setlocal
cd /d "%~dp0"
rem No side effects on a first run of the SDK.
set DOTNET_GENERATE_ASPNET_CERTIFICATE=false
set DOTNET_NOLOGO=1
set DOTNET=dotnet
if exist .tools\dotnet\dotnet.exe set DOTNET=.tools\dotnet\dotnet.exe
rem A running copy would lock the exe.
if exist bin\ControlCenter.exe start "" /wait bin\ControlCenter.exe --quit
"%DOTNET%" build ControlCenter.csproj -c Release --nologo -v quiet || exit /b 1
echo Built bin\ControlCenter.exe
