@echo off
cd /d "%~dp0"
set "net=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
"%net%\csc.exe" /nologo /codepage:65001 /target:winexe /out:ChatOutline04.exe /lib:"%net%\WPF" /r:UIAutomationClient.dll,UIAutomationTypes.dll,WindowsBase.dll,System.Windows.Forms.dll,System.Drawing.dll ChatOutline.cs
if errorlevel 1 exit /b 1
start "" /wait ChatOutline04.exe --test
exit /b %errorlevel%
