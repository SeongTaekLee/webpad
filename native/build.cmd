@echo off
rem Build the native WebPad.exe (Scintilla) with the C# compiler that ships with Windows (.NET Framework 4, C# 5).
rem Needs the Scintilla5.NET package unpacked in native\scintilla (see native\get-scintilla.cmd).
rem Needs the D2Coding font in native\d2coding (see native\get-d2coding.cmd).
rem Usage: native\build.cmd [output-dir]   (default: dist)
setlocal
cd /d "%~dp0.."
set OUT=%~1
if "%OUT%"=="" set OUT=dist
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
set SC=native\scintilla
if not exist "%OUT%" mkdir "%OUT%"
"%CSC%" /nologo /codepage:65001 /optimize+ /target:winexe /platform:anycpu /nowarn:1591 ^
  /win32icon:launcher\webpad.ico ^
  /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll ^
  /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /reference:System.Xml.dll /reference:System.Core.dll ^
  /reference:%SC%\lib\net462\Scintilla.NET.dll ^
  /resource:%SC%\lib\net462\Scintilla.NET.dll,lib/Scintilla.NET.dll ^
  /resource:%SC%\runtimes\win-x64\native\Scintilla.dll,native/x64/Scintilla.dll ^
  /resource:%SC%\runtimes\win-x64\native\Lexilla.dll,native/x64/Lexilla.dll ^
  /resource:%SC%\runtimes\win-x86\native\Scintilla.dll,native/x86/Scintilla.dll ^
  /resource:%SC%\runtimes\win-x86\native\Lexilla.dll,native/x86/Lexilla.dll ^
  /resource:%SC%\runtimes\win-arm64\native\Scintilla.dll,native/arm64/Scintilla.dll ^
  /resource:%SC%\runtimes\win-arm64\native\Lexilla.dll,native/arm64/Lexilla.dll ^
  /resource:native\d2coding\D2Coding.ttf,font/D2Coding.ttf ^
  /resource:native\d2coding\OFL.txt,font/D2Coding-OFL.txt ^
  /out:%OUT%\WebPad.exe native\src\*.cs
if errorlevel 1 exit /b 1
rem Release zip holding only the exe: browsers block a bare unsigned exe more often than a zip.
if exist "%OUT%\WebPad.zip" del "%OUT%\WebPad.zip"
powershell -NoProfile -Command "Compress-Archive -Path '%OUT%\WebPad.exe' -DestinationPath '%OUT%\WebPad.zip' -CompressionLevel Optimal"
endlocal
