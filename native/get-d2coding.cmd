@echo off
rem Download the D2Coding font (NAVER, SIL Open Font License 1.1) from its official GitHub release
rem and put the regular face and the license text into native\d2coding. native\build.cmd embeds both in the exe.
setlocal
cd /d "%~dp0"
set VER=1.4.0
set NAME=D2Coding-Ver1.4.0-20261003
rem SHA256 of the release zip (the digest GitHub shows for the release asset).
set SHA=17e2da5e2879006eb725b87943f7988736ef8b6c9f8b84bc8e3bdbcb8dd46744
curl -sL -o d2coding.zip https://github.com/naver/d2-coding-font/releases/download/VER%VER%/%NAME%.zip || exit /b 1
powershell -NoProfile -Command "if((Get-FileHash d2coding.zip -Algorithm SHA256).Hash.ToLower() -ne '%SHA%'){ Write-Host 'hash mismatch: d2coding.zip'; exit 1 }" || (del d2coding.zip & exit /b 1)
if exist d2coding rmdir /s /q d2coding
mkdir d2coding
powershell -NoProfile -Command "Add-Type -AssemblyName System.IO.Compression.FileSystem; $z=[IO.Compression.ZipFile]::OpenRead('d2coding.zip'); try { foreach($p in @(@('D2Coding/%NAME%.ttf','d2coding\D2Coding.ttf'),@('OFL.txt','d2coding\OFL.txt'))){ $e=$z.GetEntry($p[0]); if($e -eq $null){ Write-Host ('missing in zip: '+$p[0]); exit 1 }; [IO.Compression.ZipFileExtensions]::ExtractToFile($e,$p[1],$true) } } finally { $z.Dispose() }" || exit /b 1
del d2coding.zip
rem The extracted files must match the hashes recorded in the repository (native\d2coding.sha256).
powershell -NoProfile -Command "$bad=0; foreach($l in Get-Content d2coding.sha256){ $p=$l -split '\s+\*?',2; if((Get-FileHash ('d2coding/'+$p[1]) -Algorithm SHA256).Hash.ToLower() -ne $p[0]){ Write-Host ('hash mismatch: '+$p[1]); $bad=1 } }; exit $bad" || exit /b 1
endlocal
