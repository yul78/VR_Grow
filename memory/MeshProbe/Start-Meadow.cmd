@echo off
setlocal
set "PSModulePath=%SystemRoot%\System32\WindowsPowerShell\v1.0\Modules"
pushd "%~dp0..\.." || exit /b 1
set "check="
if /I "%~1"=="check" set "check=-CheckOnly"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "..\MeshProbe\Start-Meadow.ps1" -Project "." %check%
set "result=%errorlevel%"
if not "%result%"=="0" if not defined check pause
popd
exit /b %result%
