@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Start-Local-Development.ps1" %*
if errorlevel 1 pause
