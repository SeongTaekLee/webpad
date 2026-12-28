@echo off
rem Verify TextTools.cs: compile, generate expected values with the original JS (node), compare with C# output
setlocal
cd /d "%~dp0"
if not exist out mkdir out
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /optimize+ /out:out\TextToolsTest.exe ..\src\TextTools.cs TextToolsTest.cs
if errorlevel 1 exit /b 1
node gen-expected.js out\expected.txt
if errorlevel 1 exit /b 1
out\TextToolsTest.exe ..\..\tests\format out\expected.txt htmlunesc-browser.txt
exit /b %errorlevel%
