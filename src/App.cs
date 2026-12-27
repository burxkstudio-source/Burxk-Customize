using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using IOPath = System.IO.Path;
using WF = System.Windows.Forms;

[assembly: AssemblyTitle("Burxk Customizing")]
[assembly: AssemblyProduct("Burxk Customizing")]
[assembly: AssemblyVersion("3.0.0.0")]

namespace NotchDock
{
    public class App : Application
    {
        public const string Brand = "Burxk Customizing";
        public static Settings Settings;
        StartMenu start;
        NotificationPanel panel;
        ToastWindow toast;
        DateTime startClosed = DateTime.MinValue;
        public static App Current_;
        DockWindow dock;
        NotchWindow notch;
        SettingsWindow settings;
        WF.NotifyIcon tray;
        DispatcherTimer keep;

        [STAThread]
        public static void Main(string[] args)
        {
            Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata((int?)90));
            if (args.Length > 1 && args[0] == "--selftest")
            {
                Settings = new Settings();
                App test = new App();
                Current_ = test;
                test.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                Environment.ExitCode = SelfTest.Run(test, args[1]);
                return;
            }
            Settings = Settings.Load();
            if (args.Length > 0 && args[0] == "--restore")
            {
                Taskbar.Restore();
                return;
            }
            bool first;
            using (Mutex m = new Mutex(true, "BurxkCustomizing.SingleInstance", out first))
            {
                if (!first)
                {
                    MessageBox.Show("Burxk Customizing zaten çalışıyor. Saatin yanındaki simgeden veya dock'a sağ tıklayarak ayarları açabilirsin.", Brand);
                    return;
                }
                App app = new App();
                Current_ = app;
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.DispatcherUnhandledException += delegate(object o, DispatcherUnhandledExceptionEventArgs e) { Log.Write(e.Exception); e.Handled = true; };
                AppDomain.CurrentDomain.UnhandledException += delegate(object o, UnhandledExceptionEventArgs e)
                {
                    Log.Write(e.ExceptionObject as Exception ?? new Exception("bilinmeyen hata"));
                    Taskbar.Restore();
                };
                app.Startup += delegate { app.Start(); };
                app.SessionEnding += delegate { Taskbar.Restore(); };
                app.Run();
            }
        }

        void Start()
        {
            bool firstRun = Settings.FirstRun;
            if (firstRun)
            {
                string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                string pf86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)") ?? "";
                string[] defaults = {
                    IOPath.Combine(win, "explorer.exe"),
                    IOPath.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"),
                    IOPath.Combine(win, @"System32\notepad.exe")
                };
                foreach (string d in defaults) if (File.Exists(d)) Settings.Pinned.Add(d);
                Settings.FirstRun = false;
                Settings.Save();
            }

            tray = new WF.NotifyIcon();
            tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            tray.Text = Brand;
            tray.Visible = true;
            WF.ContextMenu menu = new WF.ContextMenu();
            menu.MenuItems.Add("Bildirimler", delegate { ToggleNotifications(); });
            menu.MenuItems.Add("Ayarlar", delegate { OpenSettings(); });
            menu.MenuItems.Add("Çıkış", delegate { Quit(); });
            tray.ContextMenu = menu;
            tray.DoubleClick += delegate { OpenSettings(); };

            // Explorer gorev cubugunu geri getirirse tekrar gizle.
            keep = new DispatcherTimer();
            keep.Interval = TimeSpan.FromSeconds(1);
            keep.Tick += delegate { if (Settings.HideTaskbar) Taskbar.Hide(); };
            keep.Start();

            Apply();
            Brightness.Read();
            Notifications.Arrived += delegate(Note n) { if (!Settings.DoNotDisturb && !FullScreenActive()) ShowToast(n); };
            Notifications.Start();
            // Uygulama listesi bosta hazirlansin ki Baslat menusu hizli acilsin.
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate { Shell.Apps(); }));
            if (firstRun) OpenSettings();
        }

        // Tum ayarlari yeniden uygular.
        public void Apply()
        {
            if (start != null) start.Dismiss();
            if (toast != null) toast.Close();
            WinKeyHook.Set(Settings.WinKeyMenu);
            if (dock != null) { dock.Close(); dock = null; }
            if (notch != null) { notch.Close(); notch = null; }
            if (Settings.HideTaskbar) Taskbar.Hide(); else Taskbar.Restore();
            if (Settings.DockEnabled) { dock = new DockWindow(); dock.Show(); }
            if (Settings.NotchEnabled) { notch = new NotchWindow(); notch.Show(); }
            Wallpaper.Schedule();
        }

        public void ToggleStart()
        {
            if (start != null) { start.Dismiss(); return; }
            // Dis tiklamayla yeni kapandiysa hemen yeniden acma.
            if ((DateTime.Now - startClosed).TotalMilliseconds < 250) return;
            start = new StartMenu();
            start.Closed += delegate { start = null; startClosed = DateTime.Now; };
            start.Show();
        }

        public void ShowToast(Note n)
        {
            if (toast == null) { toast = new ToastWindow(); toast.Closed += delegate { toast = null; }; }
            toast.Push(n);
        }

        public void ToggleNotifications()
        {
            if (panel != null) { panel.Dismiss(); return; }
            panel = new NotificationPanel();
            panel.Closed += delegate { panel = null; };
            panel.Prepare();
            panel.Show();
        }

        public void ApplyTheme(ThemePack t, bool alsoLock)
        {
            t.ApplyTo(Settings);
            Settings.Save();
            if (File.Exists(t.Image))
            {
                Wallpaper.Set(t.Image);
                if (alsoLock) LockScreen.Set(t.Image, null);
            }
            Apply();
        }

        public void ShowDroplet()
        {
            if (notch != null) notch.PreviewDroplet();
        }

        public void OpenSettings()
        {
            if (settings == null)
            {
                settings = new SettingsWindow();
                settings.Closed += delegate { settings = null; };
                settings.Show();
            }
            if (settings.WindowState == WindowState.Minimized) settings.WindowState = WindowState.Normal;
            settings.Activate();
        }

        public void Quit()
        {
            if (keep != null) keep.Stop();
            WinKeyHook.Set(false);
            Extras.KeepAwake = false;
            if (settings != null) settings.Close();
            if (dock != null) dock.Close();
            if (notch != null) notch.Close();
            Taskbar.Restore();
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            Shutdown();
        }

        public static bool FullScreenActive()
        {
            IntPtr h = Native.GetForegroundWindow();
            if (h == IntPtr.Zero) return false;
            string cls = Native.ClassOf(h);
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls.StartsWith("Windows.UI")) return false;
            uint pid;
            Native.GetWindowThreadProcessId(h, out pid);
            if (pid == (uint)Process.GetCurrentProcess().Id) return false;
            // Buyutulmus (basligi olan) pencere tam ekran sayilmaz.
            if (Native.IsZoomed(h) && (Native.GetWindowLong(h, Native.GWL_STYLE) & 0x00C00000) == 0x00C00000) return false;
            RECT r;
            if (!Native.GetWindowRect(h, out r)) return false;
            System.Drawing.Rectangle b = WF.Screen.PrimaryScreen.Bounds;
            return r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom;
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool Autostart
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue("BurxkCustomizing") != null;
            }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue("BurxkCustomizing", "\"" + Assembly.GetExecutingAssembly().Location + "\"");
                    else k.DeleteValue("BurxkCustomizing", false);
                }
            }
        }
    }
}
