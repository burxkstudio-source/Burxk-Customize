# Setup.exe'yi gercek fare tiklamasiyla sinar: "Kur" -> kurulum -> "Bitti".
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -Namespace T -Name Mouse -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, System.UIntPtr extra);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(System.IntPtr h);
'@
$exe = "$env:LOCALAPPDATA\Programs\BurxkCustomizing\BurxkCustomizing.exe"
$p = Start-Process dist\Setup.exe -PassThru

function Find-Text($name, $seconds) {
    for ($i = 0; $i -lt $seconds * 4; $i++) {
        $p.Refresh()
        if ($p.MainWindowHandle -ne 0) {
            $root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
            $condition = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
            $found = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
            if ($found) { return $found }
        }
        Start-Sleep -Milliseconds 250
    }
    return $null
}

function Click($element) {
    $r = $element.Current.BoundingRectangle
    [T.Mouse]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
    [T.Mouse]::SetCursorPos([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)) | Out-Null
    Start-Sleep -Milliseconds 200
    [T.Mouse]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 80
    [T.Mouse]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
}

try {
    $button = Find-Text 'Kur' 30
    if (-not $button) { throw 'Kur dugmesi bulunamadi' }
    Start-Sleep 2
    Click $button
    $done = Find-Text 'Bitti' 40
    if (-not $done) { throw 'Kur tiklandi ama kurulum ilerlemedi' }
    if (-not (Test-Path $exe)) { throw 'exe kurulmadi' }
    Write-Host 'Tiklayarak kurulum basarili'
    Click $done
    if (-not $p.WaitForExit(10000)) { throw 'Bitti dugmesi pencereyi kapatmadi' }
    Write-Host 'Bitti dugmesi calisti'
    Start-Sleep 3
    if (-not (Get-Process BurxkCustomizing -ErrorAction SilentlyContinue)) { throw 'Uygulama acilmadi' }
    Write-Host 'Uygulama acildi'
}
finally {
    if (-not $p.HasExited) { $p.Kill() }
    Get-Process BurxkCustomizing -ErrorAction SilentlyContinue | Stop-Process -Force
}
