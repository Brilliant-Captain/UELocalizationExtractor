@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\launch.ps1" %*
if errorlevel 1 (
  echo.
  echo Startup failed. See the message above and the GitHub Releases page.
  pause
  exit /b 1
)
