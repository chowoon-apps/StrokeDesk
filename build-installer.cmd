@echo off
setlocal
cd /d "%~dp0"
call build.cmd
if errorlevel 1 exit /b 1
set "NSIS="
for %%P in ("%ProgramFiles(x86)%\NSIS\makensis.exe" "%ProgramFiles%\NSIS\makensis.exe") do if exist %%P set "NSIS=%%~P"
if not defined NSIS for %%P in (makensis.exe) do set "NSIS=%%~$PATH:P"
if not defined NSIS (echo NSIS 3 makensis.exe is required. Install: winget install NSIS.NSIS & exit /b 1)
copy /y settings.xml build\StrokeDesk\settings.xml >nul || exit /b 1
"%NSIS%" /V2 installer\StrokeDesk.nsi || exit /b 1
echo Built build\StrokeDesk-1.9.2-Setup.exe
