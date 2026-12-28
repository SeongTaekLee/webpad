@echo off
rem Lexer.cs tests: generate expected values from the original JS (index.html), build the C# lexer, compare.
rem   run-lexer.cmd          everything (diff + live + perf)
rem   run-lexer.cmd diff     char-by-char comparison with the original JS only
rem   run-lexer.cmd live     real Scintilla control vs pure function only
rem   run-lexer.cmd perf     200,000-line timing only
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set SCI=..\scintilla
if not exist out mkdir out
if not exist out\runtimes\win-x64\native mkdir out\runtimes\win-x64\native
copy /y %SCI%\lib\net462\Scintilla.NET.dll out\ >nul || exit /b 1
copy /y %SCI%\runtimes\win-x64\native\*.dll out\runtimes\win-x64\native\ >nul || exit /b 1

if "%1"=="live" if exist out\lexer-expected\manifest.txt goto build
if "%1"=="perf" goto build
node gen-lexer-expected.js || exit /b 1

:build
"%CSC%" /nologo /codepage:65001 /optimize+ /platform:x64 /target:exe /out:out\LexerTest.exe ^
  /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Xml.dll /reference:System.Core.dll ^
  /reference:out\Scintilla.NET.dll ^
  ..\src\Lexer.cs LexerTest.cs || exit /b 1
out\LexerTest.exe %*
