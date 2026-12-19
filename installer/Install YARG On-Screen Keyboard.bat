@echo off
rem Double-click to install BepInEx (if needed) and the YARG On-Screen Keyboard into YARG.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" %*
echo.
pause
