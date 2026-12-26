$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$root   = Split-Path -Parent $PSScriptRoot
$target = Join-Path $env:LOCALAPPDATA 'Programs\BurxkCustomizing'
$exe    = Join-Path $target 'BurxkCustomizing.exe'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$links  = @((Join-Path ([Environment]::GetFolderPath('Desktop')) 'Burxk Customizing.lnk'),
            (Join-Path ([Environment]::GetFolderPath('Programs')) 'Burxk Customizing.lnk'))

[xml]$xaml = @'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Burxk Customizing Kurulum" Width="520" Height="640" WindowStyle="None" AllowsTransparency="True"
        Background="Transparent" WindowStartupLocation="CenterScreen" FontFamily="Segoe UI Variable Text, Segoe UI">
  <Window.Resources>
    <LinearGradientBrush x:Key="Neon" StartPoint="0,0" EndPoint="1,1">
      <GradientStop Color="#22E4FF" Offset="0"/><GradientStop Color="#7C5CFF" Offset="0.5"/><GradientStop Color="#FF4FD8" Offset="1"/>
    </LinearGradientBrush>
    <Style TargetType="CheckBox">
      <Setter Property="Foreground" Value="#F4F5F8"/><Setter Property="FontSize" Value="13.5"/><Setter Property="Margin" Value="0,7"/>
      <Setter Property="Cursor" Value="Hand"/>
      <Setter Property="Template"><Setter.Value>
        <ControlTemplate TargetType="CheckBox">
          <DockPanel Background="Transparent">
            <Border x:Name="track" DockPanel.Dock="Right" Width="42" Height="23" CornerRadius="12" Background="#2B2F3D">
              <Ellipse x:Name="knob" Width="17" Height="17" Fill="White" HorizontalAlignment="Left" Margin="3,0"/>
            </Border>
            <ContentPresenter VerticalAlignment="Center"/>
          </DockPanel>
          <ControlTemplate.Triggers>
            <Trigger Property="IsChecked" Value="True">
              <Setter TargetName="track" Property="Background" Value="{StaticResource Neon}"/>
              <Setter TargetName="knob" Property="HorizontalAlignment" Value="Right"/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>
    <Style TargetType="Button">
      <Setter Property="Foreground" Value="White"/><Setter Property="Cursor" Value="Hand"/><Setter Property="Background" Value="#22FFFFFF"/>
      <Setter Property="Template"><Setter.Value>
        <ControlTemplate TargetType="Button">
          <Border x:Name="bg" CornerRadius="14" Background="{TemplateBinding Background}" Padding="16,11">
            <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="bg" Property="Opacity" Value="0.85"/></Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter TargetName="bg" Property="Opacity" Value="0.4"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>
  </Window.Resources>
  <Grid x:Name="Root" Margin="18">
    <Border CornerRadius="28" Background="#0B0D15">
      <Border.Effect><DropShadowEffect Color="#7C5CFF" BlurRadius="28" ShadowDepth="0" Opacity="0.8"/></Border.Effect>
    </Border>
    <Grid x:Name="Lights">
      <Ellipse Width="360" Height="300" HorizontalAlignment="Left" VerticalAlignment="Top" Margin="-90,-90,0,0">
        <Ellipse.Fill><RadialGradientBrush><GradientStop Color="#4022E4FF" Offset="0"/><GradientStop Color="#0022E4FF" Offset="1"/></RadialGradientBrush></Ellipse.Fill>
      </Ellipse>
      <Ellipse Width="380" Height="320" HorizontalAlignment="Right" VerticalAlignment="Bottom" Margin="0,0,-100,-90">
        <Ellipse.Fill><RadialGradientBrush><GradientStop Color="#3CFF4FD8" Offset="0"/><GradientStop Color="#00FF4FD8" Offset="1"/></RadialGradientBrush></Ellipse.Fill>
      </Ellipse>
    </Grid>
    <Border CornerRadius="28" BorderThickness="1.3" BorderBrush="{StaticResource Neon}"/>
    <Button x:Name="CloseButton" Content="✕" Width="44" HorizontalAlignment="Right" VerticalAlignment="Top" Margin="0,12,12,0" Background="Transparent"/>
    <StackPanel Margin="36,30,36,26">
      <Image x:Name="LogoImage" Width="96" Height="96"/>
      <TextBlock Text="Burxk Customizing" Foreground="White" FontSize="27" FontWeight="Bold" HorizontalAlignment="Center" Margin="0,10,0,0"/>
      <TextBlock Text="Dock · Notch · Başlat · Duvar kağıdı" Foreground="#9298A8" FontSize="13" HorizontalAlignment="Center" Margin="0,4,0,22"/>
      <Border CornerRadius="16" Background="#14FFFFFF" Padding="18,8">
        <StackPanel>
          <CheckBox x:Name="Desktop" Content="Masaüstü kısayolu" IsChecked="True"/>
          <CheckBox x:Name="Startup" Content="Windows ile birlikte başlat" IsChecked="True"/>
          <CheckBox x:Name="Launch" Content="Kurulunca hemen aç" IsChecked="True"/>
        </StackPanel>
      </Border>
      <Grid Height="8" Margin="0,22,0,8">
        <Border CornerRadius="4" Background="#22FFFFFF"/>
        <Border x:Name="Bar" CornerRadius="4" Background="{StaticResource Neon}" HorizontalAlignment="Left" Width="0"/>
      </Grid>
      <TextBlock x:Name="Status" Text="Kuruluma hazır" Foreground="#9298A8" FontSize="12.5" HorizontalAlignment="Center" TextWrapping="Wrap" TextAlignment="Center" Height="36"/>
      <Button x:Name="Install" Content="Kur" FontSize="15" FontWeight="SemiBold" Background="{StaticResource Neon}" Margin="0,6,0,8"/>
      <Button x:Name="Remove" Content="Kaldır" FontSize="12.5"/>
    </StackPanel>
  </Grid>
</Window>
'@

$window = [Windows.Markup.XamlReader]::Load((New-Object System.Xml.XmlNodeReader $xaml))
$ui = @{}
foreach ($n in 'Root','CloseButton','LogoImage','Desktop','Startup','Launch','Bar','Status','Install','Remove') { $ui[$n] = $window.FindName($n) }

$icon = New-Object Windows.Media.Imaging.BitmapImage
$icon.BeginInit(); $icon.UriSource = New-Object Uri((Join-Path $PSScriptRoot 'logo.png')); $icon.CacheOption = 'OnLoad'; $icon.EndInit()
$ui.LogoImage.Source = $icon
if (Test-Path $exe) { $ui.Install.Content = 'Güncelle' } else { $ui.Remove.Visibility = 'Collapsed' }

function Move-Bar([double]$ratio) {
    $a = New-Object Windows.Media.Animation.DoubleAnimation
    $a.To = 412 * $ratio
    $a.Duration = New-Object Windows.Duration([TimeSpan]::FromMilliseconds(600))
    $a.EasingFunction = New-Object Windows.Media.Animation.QuinticEase
    $ui.Bar.BeginAnimation([Windows.FrameworkElement]::WidthProperty, $a)
}

# Calisan surumu kapatir ve gorev cubugunu geri getirir.
function Stop-App {
    foreach ($p in @(Get-Process -Name 'BurxkCustomizing','NotchDock' -ErrorAction SilentlyContinue)) {
        $path = $p.Path
        Stop-Process -Id $p.Id -Force
        $p.WaitForExit(5000) | Out-Null
        if ($path) { Start-Process $path -ArgumentList '--restore' -Wait }
    }
}

function Fail($message) {
    Move-Bar 0
    $ui.Status.Text = $message
    $ui.Install.IsEnabled = $true
}

$ui.CloseButton.Add_Click({ $window.Close() })
$window.Add_MouseLeftButtonDown({ try { $window.DragMove() } catch {} })

$ui.Install.Add_Click({
    if ($ui.Install.Content -eq 'Bitti') { $window.Close(); return }
    try {
        $ui.Install.IsEnabled = $false
        $ui.Status.Text = 'Çalışan sürüm kapatılıyor...'; Move-Bar 0.2
        $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
        if (-not (Test-Path "$fw\csc.exe")) { $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
        if (-not (Test-Path "$fw\csc.exe")) { Fail '.NET Framework 4 derleyicisi bulunamadı.'; return }
        Stop-App
        New-Item -ItemType Directory -Force $target | Out-Null
        $ui.Status.Text = 'Uygulama derleniyor...'; Move-Bar 0.55
        $refs = 'PresentationFramework','PresentationCore','WindowsBase','System.Xaml','System.Windows.Forms','System.Drawing','System.Web.Extensions','System.Management'
        $arguments = "/nologo /codepage:65001 /target:winexe /optimize+ /out:`"$exe`" /win32manifest:app.manifest /win32icon:app.ico /lib:`"$fw\WPF`" " +
                     (($refs | ForEach-Object { "/r:$_.dll" }) -join ' ') + ' src\*.cs'
        $script:log = Join-Path $root 'derleme.log'
        $script:build = Start-Process "$fw\csc.exe" -ArgumentList $arguments -WorkingDirectory $root -WindowStyle Hidden -RedirectStandardOutput $script:log -PassThru
        $null = $script:build.Handle   # cikis kodunun okunabilmesi icin
        $script:timer = New-Object Windows.Threading.DispatcherTimer
        $script:timer.Interval = [TimeSpan]::FromMilliseconds(200)
        $script:timer.Add_Tick({
            if (-not $script:build.HasExited) { return }
            $script:timer.Stop()
            try {
                if ($script:build.ExitCode -ne 0) {
                    Fail 'Derleme hatası. derleme.log dosyasını Claude''a gönder.'
                    Start-Process notepad.exe "`"$script:log`""
                    return
                }
                $ui.Status.Text = 'Kısayollar oluşturuluyor...'; Move-Bar 0.85
                $shell = New-Object -ComObject WScript.Shell
                for ($i = 0; $i -lt $links.Count; $i++) {
                    if ($i -eq 0 -and -not $ui.Desktop.IsChecked) { continue }
                    $s = $shell.CreateShortcut($links[$i]); $s.TargetPath = $exe; $s.WorkingDirectory = $target; $s.Save()
                }
                Remove-ItemProperty $runKey -Name 'NotchDock' -ErrorAction SilentlyContinue
                if ($ui.Startup.IsChecked) { Set-ItemProperty $runKey -Name 'BurxkCustomizing' -Value "`"$exe`"" }
                else { Remove-ItemProperty $runKey -Name 'BurxkCustomizing' -ErrorAction SilentlyContinue }
                Move-Bar 1
                $ui.Status.Text = 'Kurulum tamamlandı ✓'
                $ui.Install.Content = 'Bitti'
                $ui.Install.IsEnabled = $true
                $ui.Remove.Visibility = 'Visible'
                if ($ui.Launch.IsChecked) { Start-Process $exe }
            } catch { Fail $_.Exception.Message }
        })
        $script:timer.Start()
    } catch { Fail $_.Exception.Message }
})

$ui.Remove.Add_Click({
    $answer = [Windows.MessageBox]::Show('Burxk Customizing kaldırılsın mı?', 'Burxk Customizing', 'YesNo', 'Question')
    if ($answer -ne 'Yes') { return }
    try {
        Stop-App
        if (Test-Path $exe) { Start-Process $exe -ArgumentList '--restore' -Wait }
        foreach ($l in $links) { Remove-Item $l -ErrorAction SilentlyContinue }
        Remove-ItemProperty $runKey -Name 'BurxkCustomizing' -ErrorAction SilentlyContinue
        Remove-Item $target -Recurse -Force -ErrorAction SilentlyContinue
        $ui.Status.Text = 'Kaldırıldı. Ayarların %APPDATA%\BurxkCustomizing içinde duruyor.'
        $ui.Remove.Visibility = 'Collapsed'; $ui.Install.Content = 'Kur'; $ui.Install.IsEnabled = $true; Move-Bar 0
    } catch { $ui.Status.Text = $_.Exception.Message }
})

$window.Add_Loaded({
    $fade = New-Object Windows.Media.Animation.DoubleAnimation(0, 1, (New-Object Windows.Duration([TimeSpan]::FromMilliseconds(500))))
    $ui.Root.BeginAnimation([Windows.UIElement]::OpacityProperty, $fade)
})
$window.ShowDialog() | Out-Null
