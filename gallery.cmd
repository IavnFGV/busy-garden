@echo off
rem The gallery: everything common in one window, invented data, no network.
cd /d "%~dp0"
dotnet build gallery\Palisadnik.Gallery -c Release -m:1 -v q --nologo || (pause & exit /b 1)
start "" "gallery\Palisadnik.Gallery\bin\Release\net8.0-windows\Palisadnik.Gallery.exe"
