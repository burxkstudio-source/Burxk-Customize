@echo off
taskkill /im BurxkCustomizing.exe /f >nul 2>&1
set "EXE=%LOCALAPPDATA%\Programs\BurxkCustomizing\BurxkCustomizing.exe"
if not exist "%EXE%" set "EXE=%~dp0BurxkCustomizing.exe"
if exist "%EXE%" "%EXE%" --restore
echo Gorev cubugu geri yuklendi.
pause
