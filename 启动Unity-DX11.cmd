@echo off
setlocal
set "EDITOR=D:\unity\unity6\Editor\Unity.exe"
if not exist "%EDITOR%" (
    echo Unity Editor not found: "%EDITOR%"
    pause
    exit /b 1
)
start "" "%EDITOR%" -projectPath "%~dp0." -force-d3d11
