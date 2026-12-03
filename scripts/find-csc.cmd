@echo off
rem Sets CSC to the .NET Framework 4.x C# compiler that ships with Windows.
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo error: C# compiler not found. Windows-Centered needs the .NET Framework 4.x, which is part of Windows 10 and 11. 1>&2
  exit /b 1
)
exit /b 0
