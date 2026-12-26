@echo off
rem Builds dist\WinControlCenter-portable.zip and dist\WinControlCenter-Setup.exe
setlocal
cd /d "%~dp0"
call .\build.cmd || exit /b 1
if not exist dist mkdir dist
powershell -NoProfile -Command "Compress-Archive -Force -Path bin\WinControlCenter.exe,LICENSE,README.md,README.zh-CN.md -DestinationPath dist\WinControlCenter-portable.zip" || exit /b 1
set ISCC=
for %%P in (".tools\InnoSetup" "%ProgramFiles(x86)%\Inno Setup 6" "%LOCALAPPDATA%\Programs\Inno Setup 6") do if not defined ISCC if exist "%%~P\ISCC.exe" set "ISCC=%%~P\ISCC.exe"
if not defined ISCC (
  echo Inno Setup 6 not found. Install it with: winget install JRSoftware.InnoSetup
  exit /b 1
)
"%ISCC%" /Qp installer.iss || exit /b 1
echo Built dist\WinControlCenter-portable.zip and dist\WinControlCenter-Setup.exe
