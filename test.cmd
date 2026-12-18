@echo off
setlocal
cd /d "%~dp0"
call build.cmd
if errorlevel 1 exit /b 1
set "FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "RUN=build\tests-%RANDOM%-%RANDOM%"
if exist "%RUN%" exit /b 1
mkdir "%RUN%\StrokeDesk" || exit /b 1
mkdir "%RUN%\model" || exit /b 1
copy /y build\StrokeDesk\StrokeDesk.exe "%RUN%\StrokeDesk\" >nul || exit /b 1
copy /y settings.xml "%RUN%\StrokeDesk\" >nul || exit /b 1
"%FX%\csc.exe" /nologo /codepage:65001 /main:ModelTests /out:"%RUN%\model\ModelTests.exe" /lib:"%FX%\WPF" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll /r:System.Web.Extensions.dll src\*.cs tests\ModelTests.cs || exit /b 1
"%FX%\csc.exe" /nologo /codepage:65001 /out:"%RUN%\UiTest.exe" tests\Test.cs || exit /b 1
"%FX%\csc.exe" /nologo /codepage:65001 /out:"%RUN%\ClickTest.exe" tests\ClickTest.cs || exit /b 1
"%RUN%\model\ModelTests.exe" || exit /b 1
"%RUN%\StrokeDesk\StrokeDesk.exe" --check-settings "%RUN%\StrokeDesk\settings.xml"
if errorlevel 1 (echo FAIL check-settings & exit /b 1)
cd /d "%RUN%"
UiTest.exe StrokeDesk\StrokeDesk.exe || exit /b 1
ClickTest.exe || exit /b 1
echo Passed model, settings check, UI and click regression tests.
