@echo off
rem Build WebPad.exe with the C# compiler that ships with Windows (.NET Framework 4).
rem Needs the WebView2 SDK unpacked in launcher\webview2 (see launcher\get-webview2.cmd).
setlocal
cd /d "%~dp0.."
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
set WV=launcher\webview2
if not exist dist mkdir dist
"%CSC%" /nologo /codepage:65001 /optimize+ /target:winexe /platform:anycpu ^
  /win32icon:launcher\webpad.ico ^
  /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll ^
  /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll ^
  /reference:%WV%\lib\net462\Microsoft.Web.WebView2.Core.dll /reference:%WV%\lib\net462\Microsoft.Web.WebView2.WinForms.dll ^
  /resource:%WV%\lib\net462\Microsoft.Web.WebView2.Core.dll,lib/Microsoft.Web.WebView2.Core.dll ^
  /resource:%WV%\lib\net462\Microsoft.Web.WebView2.WinForms.dll,lib/Microsoft.Web.WebView2.WinForms.dll ^
  /resource:%WV%\runtimes\win-x64\native\WebView2Loader.dll,bin/x64/WebView2Loader.dll ^
  /resource:%WV%\runtimes\win-x86\native\WebView2Loader.dll,bin/x86/WebView2Loader.dll ^
  /resource:%WV%\runtimes\win-arm64\native\WebView2Loader.dll,bin/arm64/WebView2Loader.dll ^
  /resource:index.html,app/index.html ^
  /resource:fonts\NanumGothicCoding-R.woff2,app/fonts/NanumGothicCoding-R.woff2 ^
  /resource:fonts\NanumGothicCoding-B.woff2,app/fonts/NanumGothicCoding-B.woff2 ^
  /resource:fonts\OFL.txt,app/fonts/OFL.txt ^
  /resource:icons\icon.svg,app/icons/icon.svg ^
  /out:dist\WebPad.exe launcher\WebPad.cs
rem Release zip holding only the exe: browsers block a bare unsigned exe more often than a zip.
if exist dist\WebPad.zip del dist\WebPad.zip
powershell -NoProfile -Command "Compress-Archive -Path dist\WebPad.exe -DestinationPath dist\WebPad.zip -CompressionLevel Optimal"
rem Since 2.0 the released exe is the native one (native\src). The CI workflow calls this script, so it goes on to build
rem the native exe, which replaces dist\WebPad.exe and dist\WebPad.zip. To keep the old WebView2 exe: set WEBPAD_LEGACY=1
if "%WEBPAD_LEGACY%"=="1" goto done
if not exist native\scintilla\lib\net462\Scintilla.NET.dll call native\get-scintilla.cmd || exit /b 1
call native\build.cmd || exit /b 1
:done
endlocal
