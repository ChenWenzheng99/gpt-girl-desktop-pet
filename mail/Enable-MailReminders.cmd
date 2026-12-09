@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Register-MailBridge.ps1" -PetExecutable "%~dp0..\GPT-Girl-Desktop-Pet.exe"
if errorlevel 1 (
    pause
    exit /b 1
)
