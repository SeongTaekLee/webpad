@echo off
rem Download the Scintilla5.NET package (MIT) from NuGet and unpack it into native\scintilla.
setlocal
cd /d "%~dp0"
set VER=7.1.1
curl -sL -o scintilla.zip https://api.nuget.org/v3-flatcontainer/scintilla5.net/%VER%/scintilla5.net.%VER%.nupkg || exit /b 1
if exist scintilla rmdir /s /q scintilla
powershell -NoProfile -Command "Expand-Archive -Path scintilla.zip -DestinationPath scintilla -Force"
del scintilla.zip
rem The downloaded files must match the hashes recorded in the repository (native\scintilla.sha256).
powershell -NoProfile -Command "$bad=0; foreach($l in Get-Content scintilla.sha256){ $p=$l -split '\s+\*?',2; if((Get-FileHash ('scintilla/'+$p[1]) -Algorithm SHA256).Hash.ToLower() -ne $p[0]){ Write-Host ('hash mismatch: '+$p[1]); $bad=1 } }; exit $bad" || exit /b 1
endlocal
