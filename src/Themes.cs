using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using IOPath = System.IO.Path;

namespace NotchDock
{
    public class ThemePack
    {
        public string Name, Wallpaper, Accent, About;
        public double Neon, DockOpacity;
        public int Radius;
        public bool Light;

        ThemePack(string name, string wallpaper, string accent, double neon, double opacity, int radius, bool light, string about)
        {
            Name = name; Wallpaper = wallpaper; Accent = accent; Neon = neon; DockOpacity = opacity; Radius = radius; Light = light; About = about;
        }

        public static readonly ThemePack[] All = {
            new ThemePack("Aurora", "aurora", "#7C5CFF", 0.85, 0.62, 24, false, "Sıvı cam ve canlı neon"),
            new ThemePack("İnci", "pearl", "#B58CE0", 0.35, 0.60, 30, true, "Açık, sade ve sedefli"),
            new ThemePack("Obsidyen", "obsidian", "#5B7CFF", 0.55, 0.80, 18, false, "Koyu ve minimal"),
            new ThemePack("İpek", "silk", "#D9688F", 0.60, 0.58, 28, false, "Yumuşak gül ve mürdüm"),
            new ThemePack("Çöl Akşamı", "dunes", "#F0784A", 0.55, 0.66, 22, false, "Sıcak gün batımı"),
            new ThemePack("Derin Su", "ocean", "#17B8C4", 0.70, 0.64, 26, false, "Serin deniz tonları")
        };

        public static string Folder
        {
            get { return IOPath.Combine(IOPath.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "wallpapers"); }
        }

        public string Image { get { return IOPath.Combine(Folder, Wallpaper + ".jpg"); } }

        public void ApplyTo(Settings s)
        {
            s.ThemeName = Name;
            s.Accent = Accent; s.Neon = Neon; s.DockOpacity = DockOpacity; s.DockRadius = Radius; s.LightTheme = Light;
            s.WallpaperStyle = "fill";
            s.SlideMinutes = 0;
        }
    }

    // Kilit ekrani: sifre ekraninin arkasinda gorunen gorsel.
    public static class LockScreen
    {
        const string Script = @"param([string]$Path)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$methods = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 }
$op = ($methods | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
$action = ($methods | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' })[0]
[Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime] | Out-Null
[Windows.System.UserProfile.LockScreen,Windows.System.UserProfile,ContentType=WindowsRuntime] | Out-Null
$t = $op.MakeGenericMethod([Windows.Storage.StorageFile]).Invoke($null, @([Windows.Storage.StorageFile]::GetFileFromPathAsync($Path)))
$t.Wait()
$a = $action.Invoke($null, @([Windows.System.UserProfile.LockScreen]::SetImageFileAsync($t.Result)))
$a.Wait()
'OK'";

        public static void Set(string image, Action<bool> done)
        {
            Dispatcher ui = Dispatcher.CurrentDispatcher;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false;
                try
                {
                    string copy = IOPath.Combine(Settings.Folder, "lockscreen" + IOPath.GetExtension(image));
                    File.Copy(image, copy, true);
                    string script = IOPath.Combine(Settings.Folder, "lockscreen.ps1");
                    File.WriteAllText(script, Script, Encoding.UTF8);
                    ProcessStartInfo i = new ProcessStartInfo("powershell.exe",
                        "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\" \"" + copy + "\"");
                    i.UseShellExecute = false; i.CreateNoWindow = true; i.RedirectStandardOutput = true;
                    using (Process p = Process.Start(i))
                    {
                        ok = p.StandardOutput.ReadToEnd().Contains("OK");
                        p.WaitForExit(15000);
                    }
                }
                catch (Exception ex) { Log.Write(ex); }
                if (done != null) ui.BeginInvoke(new Action(delegate { done(ok); }));
            });
        }

        // Sifre ekranindaki bulanikligi acar/kapatir. Yonetici izni ister (UAC).
        public static bool SetClear(bool clear)
        {
            try
            {
                ProcessStartInfo i = new ProcessStartInfo("reg.exe",
                    "add \"HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\System\" /v DisableAcrylicBackgroundOnLogon /t REG_DWORD /d " + (clear ? "1" : "0") + " /f");
                i.Verb = "runas"; i.UseShellExecute = true; i.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process p = Process.Start(i)) { p.WaitForExit(); return p.ExitCode == 0; }
            }
            catch (Exception ex) { Log.Write(ex); return false; }
        }
    }
}
