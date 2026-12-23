@echo off
rem The gallery: everything common in one window, invented data, no network.
cd /d "%~dp0"
dotnet build gallery\BusyGarden.Gallery -c Release -m:1 -v q --nologo || (pause & exit /b 1)
start "" "gallery\BusyGarden.Gallery\bin\Release\net10.0-windows\BusyGarden.Gallery.exe"
