# Burxk Customizing derleme: powershell -ExecutionPolicy Bypass -File build.ps1
# Windows'un yerlesik .NET Framework derleyicisi yeterlidir. Cikti: dist\Setup.exe
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$csc = "$fw\csc.exe"
New-Item -ItemType Directory -Force dist, dist\wallpapers | Out-Null
$refs = 'PresentationFramework','PresentationCore','WindowsBase','System.Xaml','System.Windows.Forms','System.Drawing','System.Web.Extensions','System.Management','System.Xml' |
        ForEach-Object { "/r:$_.dll" }
$common = '/nologo','/codepage:65001','/target:winexe','/optimize+',"/lib:$fw\WPF",'/win32icon:app.ico'

& $csc @common @refs /out:dist\BurxkCustomizing.exe /win32manifest:app.manifest src\*.cs
if ($LASTEXITCODE -ne 0) { throw 'Uygulama derlenemedi' }
Copy-Item wallpapers\*.jpg dist\wallpapers -Force

$resources = @('/resource:dist\BurxkCustomizing.exe,app.exe', '/resource:setup\logo.png,logo.png')
$resources += Get-ChildItem wallpapers\*.jpg | ForEach-Object { "/resource:wallpapers\$($_.Name),wallpaper.$($_.Name)" }
& $csc @common @refs @resources /out:dist\Setup.exe /win32manifest:app.manifest setup\Setup.cs
if ($LASTEXITCODE -ne 0) { throw 'Setup derlenemedi' }
Write-Host 'Hazir: dist\Setup.exe'
