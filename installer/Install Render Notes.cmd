@echo off
setlocal
rem Opens install.ps1, in the "files" folder. Read it: it is short.
rem Started from PowerShell 7, Windows PowerShell would look for its modules in the wrong place.
set "PSModulePath="
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0files\install.ps1"
set "code=%errorlevel%"
if not "%code%"=="0" pause
exit /b %code%
