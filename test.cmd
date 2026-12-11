@echo off
setlocal
cd /d "%~dp0"
call build.cmd
if errorlevel 1 exit /b 1
set "FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "RUN=build\tests-%RANDOM%-%RANDOM%"
if exist "%RUN%" exit /b 1
mkdir "%RUN%\StrokeDesk" || exit /b 1
copy /y build\StrokeDesk\StrokeDesk.exe "%RUN%\StrokeDesk\" >nul || exit /b 1
copy /y settings.xml "%RUN%\StrokeDesk\" >nul || exit /b 1
"%FX%\csc.exe" /nologo /out:"%RUN%\UiTest.exe" tests\Test.cs || exit /b 1
"%FX%\csc.exe" /nologo /out:"%RUN%\ClickTest.exe" tests\ClickTest.cs || exit /b 1
cd /d "%RUN%"
UiTest.exe StrokeDesk\StrokeDesk.exe || exit /b 1
ClickTest.exe || exit /b 1
echo Passed UI and click regression tests.
