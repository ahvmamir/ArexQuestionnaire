@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0deploy-arex.ps1"
set "deploy_exit=%ERRORLEVEL%"
echo.
pause
exit /b %deploy_exit%
