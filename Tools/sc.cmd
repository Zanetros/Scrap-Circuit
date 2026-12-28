@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0sc.ps1" %*
exit /b %ERRORLEVEL%
