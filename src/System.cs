using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using IOPath = System.IO.Path;
using WF = System.Windows.Forms;

namespace NotchDock
{
    public class RunningWindow
    {
        public IntPtr Handle;
        public string Title, Exe, Aumid;

        public string Key { get { return (Aumid ?? Exe ?? Title).ToLowerInvariant(); } }
        public string IconPath { get { return Aumid != null ? "shell:AppsFolder\\" + Aumid : Exe; } }

        public bool Matches(string key)
        {
            return (Exe != null && Exe.ToLowerInvariant() == key) || (Aumid != null && Aumid.ToLowerInvariant() == key);
        }

        static readonly Dictionary<uint, string[]> processes = new Dictionary<uint, string[]>();
        static DateTime flushed = DateTime.MinValue;

        public static List<RunningWindow> All()
        {
            lock (processes) { return Enumerate(); }
        }

        static List<RunningWindow> Enumerate()
        {
            if ((DateTime.Now - flushed).TotalSeconds > 15) { processes.Clear(); flushed = DateTime.Now; }
            List<RunningWindow> list = new List<RunningWindow>();
            uint me = (uint)Process.GetCurrentProcess().Id;
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!Native.IsWindowVisible(h)) return true;
                int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
                bool app = (ex & Native.WS_EX_APPWINDOW) != 0;
                if (!app && ((ex & (Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE)) != 0 || Native.GetWindow(h, 4) != IntPtr.Zero)) return true;
                int cloaked;
                if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                string title = Native.TitleOf(h);
                if (title.Length == 0) return true;
                uint pid;
                Native.GetWindowThreadProcessId(h, out pid);
                if (pid == me) return true;
                RunningWindow w = new RunningWindow();
                w.Handle = h; w.Title = title;
                string[] info;
                if (!processes.TryGetValue(pid, out info))
                {
                    info = new string[2];
                    Native.ProcessInfo(pid, out info[0], out info[1]);
                    processes[pid] = info;
                }
                w.Exe = info[0]; w.Aumid = info[1];
                if (Native.ClassOf(h) == "ApplicationFrameWindow")
                {
                    w.Aumid = Native.WindowAumid(h);
                    w.Exe = null;
                }
                list.Add(w);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        public void Activate()
        {
            if (Native.IsIconic(Handle)) Native.ShowWindow(Handle, 9);
            if (!Native.SetForegroundWindow(Handle)) Native.SwitchToThisWindow(Handle, true);
        }

        public void Minimize() { Native.ShowWindow(Handle, 6); }
        public void Close() { Native.PostMessage(Handle, 0x0010, IntPtr.Zero, IntPtr.Zero); }
    }

    public static class Taskbar
    {
        static bool hidden;

        static APPBARDATA Data()
        {
            APPBARDATA d = new APPBARDATA();
            d.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
            d.hWnd = Native.FindWindow("Shell_TrayWnd", null);
            return d;
        }

        static void SetState(int state)
        {
            APPBARDATA d = Data();
            d.lParam = (IntPtr)state;
            Native.SHAppBarMessage(10, ref d);
        }

        static void Show(int cmd)
        {
            IntPtr main = Native.FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero) Native.ShowWindow(main, cmd);
            IntPtr h = IntPtr.Zero;
            while ((h = Native.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                Native.ShowWindow(h, cmd);
        }

        public static void Hide()
        {
            if (!hidden)
            {
                // Onceki durum diske yazilir: cokme olursa da geri yuklenebilsin.
                if (App.Settings.TaskbarState < 0)
                {
                    APPBARDATA d = Data();
                    App.Settings.TaskbarState = (int)Native.SHAppBarMessage(4, ref d);
                    App.Settings.Save();
                }
                SetState(1);
                hidden = true;
            }
            Show(0);
        }

        public static void Restore()
        {
            if (App.Settings.TaskbarState < 0) return;
            Show(5);
            SetState(App.Settings.TaskbarState);
            App.Settings.TaskbarState = -1;
            App.Settings.Save();
            hidden = false;
        }
    }

    public static class Wallpaper
    {
        static DispatcherTimer timer;
        static int index;

        public static void Remember()
        {
            if (App.Settings.OriginalWallpaper != null) return;
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
                App.Settings.OriginalWallpaper = k == null ? "" : (k.GetValue("WallPaper") as string ?? "");
            App.Settings.Save();
        }

        public static void Set(string path)
        {
            Remember();
            string style = "10", tile = "0";
            switch (App.Settings.WallpaperStyle)
            {
                case "fit": style = "6"; break;
                case "stretch": style = "2"; break;
                case "center": style = "0"; break;
                case "tile": style = "0"; tile = "1"; break;
                case "span": style = "22"; break;
            }
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
            {
                k.SetValue("WallpaperStyle", style);
                k.SetValue("TileWallpaper", tile);
            }
            Native.SystemParametersInfo(20, 0, path, 3);
        }

        public static void Gradient(string from, string to)
        {
            System.Drawing.Rectangle b = WF.Screen.PrimaryScreen.Bounds;
            DrawingVisual v = new DrawingVisual();
            using (DrawingContext dc = v.RenderOpen())
            {
                Rect full = new Rect(0, 0, b.Width, b.Height);
                dc.DrawRectangle(new LinearGradientBrush(Theme.Parse(from), Theme.Parse(to), new Point(0, 0), new Point(1, 1)), null, full);
                RadialGradientBrush glow = new RadialGradientBrush(Color.FromArgb(70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
                glow.Center = glow.GradientOrigin = new Point(0.75, 0.2);
                dc.DrawRectangle(glow, null, full);
            }
            RenderTargetBitmap bmp = new RenderTargetBitmap(b.Width, b.Height, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(v);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            string file = IOPath.Combine(Settings.Folder, "gradient-" + from.TrimStart('#') + "-" + to.TrimStart('#') + ".png");
            using (FileStream fs = File.Create(file)) enc.Save(fs);
            Set(file);
        }

        public static void Restore()
        {
            if (App.Settings.OriginalWallpaper != null)
                Native.SystemParametersInfo(20, 0, App.Settings.OriginalWallpaper, 3);
        }

        public static List<string> Images(string folder)
        {
            List<string> list = new List<string>();
            try
            {
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                    foreach (string f in Directory.GetFiles(folder))
                    {
                        string e = IOPath.GetExtension(f).ToLowerInvariant();
                        if (e == ".jpg" || e == ".jpeg" || e == ".png" || e == ".bmp") list.Add(f);
                    }
            }
            catch (Exception ex) { Log.Write(ex); }
            return list;
        }

        public static void Next()
        {
            List<string> l = Images(App.Settings.SlideFolder);
            if (l.Count == 0) return;
            index = (index + 1) % l.Count;
            Set(l[index]);
        }

        public static void Schedule()
        {
            if (timer == null)
            {
                timer = new DispatcherTimer();
                timer.Tick += delegate { try { Next(); } catch (Exception ex) { Log.Write(ex); } };
            }
            timer.Stop();
            if (App.Settings.SlideMinutes > 0 && Images(App.Settings.SlideFolder).Count > 0)
            {
                timer.Interval = TimeSpan.FromMinutes(App.Settings.SlideMinutes);
                timer.Start();
            }
        }
    }
}
