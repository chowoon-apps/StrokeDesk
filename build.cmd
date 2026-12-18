@echo off
setlocal
cd /d "%~dp0"
set "FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" (echo .NET Framework 4.x x64 C# compiler is required. & exit /b 1)
if not exist "build\StrokeDesk\" mkdir "build\StrokeDesk"
"%FX%\csc.exe" /nologo /codepage:65001 /target:winexe /main:Program /optimize+ /win32icon:assets\pointer.ico /out:build\StrokeDesk\StrokeDesk.exe /lib:"%FX%\WPF" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll /r:System.Web.Extensions.dll src\*.cs
if errorlevel 1 exit /b 1
if not exist "build\StrokeDesk\settings.xml" copy /y settings.xml "build\StrokeDesk\settings.xml" >nul
if errorlevel 1 exit /b 1
echo Built build\StrokeDesk\StrokeDesk.exe
