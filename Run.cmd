@echo off
cd /d "%~dp0"
if not exist ChatOutline04.exe call build.cmd
if errorlevel 1 exit /b 1
start "" ChatOutline04.exe
