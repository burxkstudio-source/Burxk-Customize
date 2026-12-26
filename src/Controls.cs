using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using IOPath = System.IO.Path;

namespace NotchDock
{
    // Wi-Fi / Bluetooth: Windows'un Radios API'si, yerlesik PowerShell uzerinden.
    public static class Radios
    {
        public static volatile string Wifi;       // "On", "Off" veya null (bilinmiyor / yok)
        public static volatile string Bluetooth;
        public static volatile string Ssid;
        public static volatile bool Busy;

        const string Script = @"param([string]$Kind='', [string]$State='')
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$asTask = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
function Await($op, $type) { $t = $asTask.MakeGenericMethod($type).Invoke($null, @($op)); $t.Wait(-1) | Out-Null; $t.Result }
[Windows.Devices.Radios.Radio,Windows.System.Devices,ContentType=WindowsRuntime] | Out-Null
[Windows.Devices.Radios.RadioAccessStatus,Windows.System.Devices,ContentType=WindowsRuntime] | Out-Null
Await ([Windows.Devices.Radios.Radio]::RequestAccessAsync()) ([Windows.Devices.Radios.RadioAccessStatus]) | Out-Null
$radios = Await ([Windows.Devices.Radios.Radio]::GetRadiosAsync()) ([System.Collections.Generic.IReadOnlyList[Windows.Devices.Radios.Radio]])
foreach ($r in $radios) {
  if ($Kind -ne '' -and $r.Kind.ToString() -eq $Kind) { Await ($r.SetStateAsync($State)) ([Windows.Devices.Radios.RadioAccessStatus]) | Out-Null }
  Write-Output ($r.Kind.ToString() + '=' + $r.State.ToString())
}";

        public static void Refresh() { Run("", ""); }

        public static void Toggle(string kind)
        {
            string now = kind == "WiFi" ? Wifi : Bluetooth;
            if (now != null) Run(kind, now == "On" ? "Off" : "On");
        }

        static void Run(string kind, string state)
        {
            if (Busy) return;
            Busy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string file = IOPath.Combine(Settings.Folder, "radio.ps1");
                    File.WriteAllText(file, Script, Encoding.UTF8);
                    string o = Capture("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + file + "\" " + kind + " " + state);
                    string wifi = null, bt = null;
                    foreach (string line in o.Split('\n'))
                    {
                        string[] kv = line.Trim().Split('=');
                        if (kv.Length != 2) continue;
                        if (kv[0] == "WiFi") wifi = kv[1];
                        if (kv[0] == "Bluetooth") bt = kv[1];
                    }
                    Wifi = wifi; Bluetooth = bt;
                    string ssid = null;
                    if (wifi == "On")
                        foreach (string line in Capture("netsh.exe", "wlan show interfaces").Split('\n'))
                        {
                            string t = line.Trim();
                            int i = t.IndexOf(':');
                            if (i > 0 && t.StartsWith("SSID")) { ssid = t.Substring(i + 1).Trim(); break; }
                        }
                    Ssid = ssid;
                }
                catch (Exception ex) { Log.Write(ex); }
                finally { Busy = false; }
            });
        }

        static string Capture(string exe, string args)
        {
            ProcessStartInfo i = new ProcessStartInfo(exe, args);
            i.UseShellExecute = false; i.CreateNoWindow = true; i.RedirectStandardOutput = true;
            i.StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
            using (Process p = Process.Start(i))
            {
                string o = p.StandardOutput.ReadToEnd();
                p.WaitForExit(10000);
                return o;
            }
        }
    }

    // Ekran parlakligi (genelde yalnizca dizustu ekranlarinda desteklenir).
    public static class Brightness
    {
        public static volatile int Value = -1;
        static volatile int wanted = -1;
        static int working;

        public static void Read()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                        foreach (ManagementObject o in s.Get()) { Value = Convert.ToInt32(o["CurrentBrightness"]); break; }
                }
                catch { Value = -1; }
            });
        }

        public static void Set(int value)
        {
            wanted = value; Value = value;
            if (Interlocked.Exchange(ref working, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    int done = -1;
                    while (done != wanted)
                    {
                        done = wanted;
                        using (ManagementClass c = new ManagementClass("root\\WMI", "WmiMonitorBrightnessMethods", null))
                            foreach (ManagementObject o in c.GetInstances()) o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)done });
                    }
                }
                catch (Exception ex) { Log.Write(ex); }
                finally { Interlocked.Exchange(ref working, 0); }
            });
        }
    }

    public static class Extras
    {
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, string l, uint flags, uint timeout, out IntPtr result);

        const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        static bool awake;
        public static bool KeepAwake
        {
            get { return awake; }
            set { awake = value; SetThreadExecutionState(value ? 0x80000003u : 0x80000000u); }
        }

        public static bool WindowsDark
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Personalize))
                {
                    if (k == null) return false;
                    object v = k.GetValue("AppsUseLightTheme");
                    return v is int && (int)v == 0;
                }
            }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Personalize))
                {
                    k.SetValue("AppsUseLightTheme", value ? 0 : 1, RegistryValueKind.DWord);
                    k.SetValue("SystemUsesLightTheme", value ? 0 : 1, RegistryValueKind.DWord);
                }
                IntPtr r;
                SendMessageTimeout((IntPtr)0xFFFF, 0x001A, IntPtr.Zero, "ImmersiveColorSet", 2, 100, out r);
            }
        }

        // Zamanlayici; notch yeniden olusturulsa da surer.
        public static DateTime? TimerEnd;
    }
}
