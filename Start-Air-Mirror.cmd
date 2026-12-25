@echo off
rem Starts Air Mirror from the folder that scripts\publish.ps1 builds.
set "EXE=%~dp0dist\AirMirror\AirMirror.exe"
if not exist "%EXE%" (
  echo Air Mirror has not been built yet. Run this once, then try again:
  echo   powershell -NoProfile -ExecutionPolicy Bypass -File scripts\publish.ps1
  pause
  exit /b 1
)
start "" "%EXE%"
