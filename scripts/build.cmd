@echo off
rem Builds bin\Windows-Centered.exe using the C# compiler that ships with Windows
rem (.NET Framework 4.x). No Visual Studio or .NET SDK needed.
setlocal

set "ROOT=%~dp0.."
call "%~dp0find-csc.cmd" || exit /b 1

if not exist "%ROOT%\bin" mkdir "%ROOT%\bin"

"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ ^
  /out:"%ROOT%\bin\Windows-Centered.exe" ^
  /win32manifest:"%ROOT%\src\app.manifest" ^
  /win32icon:"%ROOT%\assets\icon.ico" ^
  /resource:"%ROOT%\assets\icon.ico",WindowsCentered.icon.ico ^
  /reference:System.dll /reference:System.Core.dll ^
  /reference:System.Drawing.dll /reference:System.Windows.Forms.dll ^
  /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll ^
  "%ROOT%\src\*.cs"
if errorlevel 1 exit /b 1

echo Built bin\Windows-Centered.exe
