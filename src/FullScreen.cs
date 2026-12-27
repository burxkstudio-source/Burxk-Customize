using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using SD = System.Drawing;
using WF = System.Windows.Forms;

namespace NotchDock
{
    // Tam ekran sistemi: tek yerden algilar, degisince notch, dock ve bildirimlere haber verir.
    public static class FullScreen
    {
        public static bool Active { get; private set; }         // gercek tam ekran (F11, video, oyun)
        public static bool Maximized { get; private set; }      // buyutulmus pencere (yalnizca notch cekilir)
        public static event Action<bool> Changed;

        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);

        const int WS_CAPTION = 0x00C00000, WS_THICKFRAME = 0x00040000, WS_EX_TRANSPARENT = 0x20;

        static DispatcherTimer timer, soon;
        static IntPtr hook;
        static WinEventProc proc;   // GC toplamasin

        public static void Start()
        {
            if (timer != null) return;
            timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromMilliseconds(250);
            timer.Tick += delegate { Refresh(); };
            timer.Start();
            // On plandaki pencere degisince beklemeden bak.
            soon = new DispatcherTimer();
            soon.Interval = TimeSpan.FromMilliseconds(90);
            soon.Tick += delegate { soon.Stop(); Refresh(); };
            proc = delegate { soon.Stop(); soon.Start(); };
            hook = SetWinEventHook(3, 3, IntPtr.Zero, proc, 0, 0, 0);
        }

        public static void Stop()
        {
            if (timer != null) { timer.Stop(); soon.Stop(); timer = null; }
            if (hook != IntPtr.Zero) { UnhookWinEvent(hook); hook = IntPtr.Zero; }
        }

        static void Refresh()
        {
            try
            {
                bool max;
                bool full = Detect(out max);
                Set(App.Settings.HideInFullScreen && full, App.Settings.HideOnMaximized && max);
            }
            catch (Exception ex) { Log.Write(ex); }
        }

        public static void Set(bool full, bool max = false)
        {
            if (full == Active && max == Maximized) return;
            Active = full;
            Maximized = max;
            Action<bool> h = Changed;
            if (h != null) h(full || max);
        }

        // Pencere ana ekrani gercekten tam kapliyor mu? Buyutulmus cerceveli pencere sayilmaz.
        public static bool Covers(RECT r, SD.Rectangle screen, bool zoomed, int style)
        {
            if (zoomed && ((style & WS_CAPTION) == WS_CAPTION || (style & WS_THICKFRAME) != 0)) return false;
            return r.Left <= screen.Left && r.Top <= screen.Top && r.Right >= screen.Right && r.Bottom >= screen.Bottom;
        }

        public static bool Detect()
        {
            bool max;
            return Detect(out max);
        }

        public static bool Detect(out bool maximized)
        {
            maximized = false;
            // 3: tam ekran Direct3D oyunu, 4: sunum modu.
            int state;
            if (SHQueryUserNotificationState(out state) == 0 && (state == 3 || state == 4)) return true;

            SD.Rectangle screen = WF.Screen.PrimaryScreen.Bounds;
            uint own = (uint)Process.GetCurrentProcess().Id;
            bool result = false, big = false;
            // Ustten alta tara: odak ikinci ekrana gecse bile ana ekrandaki tam ekran video unutulmaz.
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
                uint pid;
                Native.GetWindowThreadProcessId(h, out pid);
                if (pid == own) return true;
                int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
                if ((ex & (Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | WS_EX_TRANSPARENT)) != 0) return true;
                int cloaked;
                if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                string cls = Native.ClassOf(h);
                if (cls == "Progman" || cls == "WorkerW") return false;
                if (cls.StartsWith("Windows.UI") || cls == "MultitaskingViewFrame" || cls == "XamlExplorerHostIslandWindow") return true;
                RECT r;
                if (!Native.GetWindowRect(h, out r)) return true;
                if (Covers(r, screen, Native.IsZoomed(h), Native.GetWindowLong(h, Native.GWL_STYLE))) { result = true; return false; }
                // Buyuk bir normal pencere ustteyse tam ekran yok; kucuk pencereleri atla.
                SD.Rectangle part = SD.Rectangle.Intersect(screen, SD.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom));
                if ((long)part.Width * part.Height < (long)screen.Width * screen.Height / 4) return true;
                big = Native.IsZoomed(h);
                return false;
            }, IntPtr.Zero);
            maximized = big;
            return result;
        }
    }
}
