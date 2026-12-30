@echo off
rem CsvGrid / DiffView 시험을 빌드해서 돌린다.  native\tests\run-controls.cmd
rem 결과물은 native\tests\out\ 에 생긴다 (시험 exe, js-ref.json, 화면 png).
setlocal
chcp 65001 >nul
set HERE=%~dp0
set OUT=%HERE%out
set SRC=%HERE%..\src
set SCI=%HERE%..\scintilla
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%OUT%" mkdir "%OUT%"

echo == 원본 JS 기준 결과 만들기
node "%HERE%js-ref.js" || exit /b 1

echo == 빌드
"%CSC%" /nologo /codepage:65001 /target:exe /out:"%OUT%\CsvGridTest.exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll "%SRC%\CsvGrid.cs" "%SRC%\ToolRow.cs" "%HERE%CsvGridTest.cs" || exit /b 1
"%CSC%" /nologo /codepage:65001 /target:exe /out:"%OUT%\DiffViewTest.exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll /reference:"%SCI%\lib\net462\Scintilla.NET.dll" "%SRC%\DiffView.cs" "%SRC%\ToolRow.cs" "%HERE%DiffViewTest.cs" || exit /b 1

rem Scintilla.NET 은 관리 DLL 옆의 runtimes\win-x64\native 에서 Scintilla.dll / Lexilla.dll 을 찾는다
copy /y "%SCI%\lib\net462\Scintilla.NET.dll" "%OUT%\" >nul
if not exist "%OUT%\runtimes\win-x64\native" mkdir "%OUT%\runtimes\win-x64\native"
copy /y "%SCI%\runtimes\win-x64\native\*.dll" "%OUT%\runtimes\win-x64\native\" >nul

set RC=0
echo == CsvGridTest
"%OUT%\CsvGridTest.exe" || set RC=1
echo == DiffViewTest
"%OUT%\DiffViewTest.exe" || set RC=1
if %RC%==0 (echo == 모두 통과) else (echo == 실패가 있어요)
exit /b %RC%
