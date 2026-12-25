@echo off
rem Builds with the C# compiler that ships with Windows. Nothing to install.
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" echo .NET Framework 4 compiler not found. & exit /b 1
if not exist build mkdir build
set REFS=/r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll
"%CSC%" /nologo /platform:x64 %REFS% /win32manifest:src\app.manifest /main:ControllerScreenshot.Tests /out:build\Tests.exe tests\Tests.cs src\*.cs || exit /b 1
build\Tests.exe || exit /b 1
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ %REFS% /win32manifest:src\app.manifest /win32icon:src\app.ico /out:build\ControllerScreenshot.exe src\*.cs || exit /b 1
echo Built build\ControllerScreenshot.exe
