@echo off
rem Kurulum penceresi acilmazsa bunu kullan: bu klasore derleyip baslatir.
cd /d "%~dp0"
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FW%\csc.exe" set "FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
taskkill /im BurxkCustomizing.exe /f >nul 2>&1
taskkill /im NotchDock.exe /f >nul 2>&1
"%FW%\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /out:BurxkCustomizing.exe /win32manifest:app.manifest /win32icon:app.ico /lib:"%FW%\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Management.dll src\*.cs > derleme.log 2>&1
if errorlevel 1 (
  type derleme.log
  pause
  exit /b 1
)
start "" "%~dp0BurxkCustomizing.exe"
