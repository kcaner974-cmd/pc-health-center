@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Start-Local-Development.ps1" -WithSimulatedClients %*
if errorlevel 1 pause
