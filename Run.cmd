@echo off
cd /d "%~dp0"
if not exist ChatOutline06.exe call build.cmd
if errorlevel 1 exit /b 1
start "" ChatOutline06.exe
