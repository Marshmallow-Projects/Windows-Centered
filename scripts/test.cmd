@echo off
rem Builds and runs the unit tests (centering math and shortcut parsing).
setlocal

set "ROOT=%~dp0.."
call "%~dp0find-csc.cmd" || exit /b 1

if not exist "%ROOT%\bin" mkdir "%ROOT%\bin"

"%CSC%" /nologo /target:exe /platform:anycpu ^
  /out:"%ROOT%\bin\Tests.exe" ^
  /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll ^
  "%ROOT%\tests\Tests.cs" "%ROOT%\src\CenterMath.cs" "%ROOT%\src\Hotkey.cs"
if errorlevel 1 exit /b 1

"%ROOT%\bin\Tests.exe"
