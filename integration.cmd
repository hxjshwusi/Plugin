@echo off
cd /d "%~dp0"
set "net=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
"%net%\csc.exe" /nologo /codepage:65001 /main:Fixture /out:Fixture.exe /lib:"%net%\WPF" /r:UIAutomationClient.dll,UIAutomationTypes.dll,WindowsBase.dll,System.Windows.Forms.dll,System.Drawing.dll,PresentationFramework.dll,PresentationCore.dll,System.Xaml.dll ChatOutline.cs Fixture.cs
if errorlevel 1 exit /b 1
Fixture.exe
