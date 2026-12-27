using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NotchDock
{
    public class OverlayWindow : Window
    {
        public IntPtr Handle;

        // Explorer'dan birakilan dosya asla "tasindi" sayilmasin; yoksa asli silinebilir.
        protected static void SafeEffect(DragEventArgs e)
        {
            if (e.Data.GetDataPresent("NotchDockPin")) e.Effects = DragDropEffects.Move;
            else if ((e.AllowedEffects & DragDropEffects.Link) != 0) e.Effects = DragDropEffects.Link;
            else e.Effects = e.AllowedEffects & DragDropEffects.Copy;
            e.Handled = true;
        }

        public OverlayWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            UseLayoutRounding = true;
            SourceInitialized += delegate
            {
                Handle = new WindowInteropHelper(this).Handle;
                int ex = Native.GetWindowLong(Handle, Native.GWL_EXSTYLE);
                Native.SetWindowLong(Handle, Native.GWL_EXSTYLE, ex | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
            };
        }

        public void KeepOnTop()
        {
            Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013);
        }

        // Imlec konumu, WPF birimlerinde (ekran koordinati).
        public Point Cursor_()
        {
            POINT p;
            Native.GetCursorPos(out p);
            PresentationSource src = PresentationSource.FromVisual(this);
            Point pt = new Point(p.X, p.Y);
            if (src != null) pt = src.CompositionTarget.TransformFromDevice.Transform(pt);
            return pt;
        }
    }

    class DockItem
    {
        public string Name, PinPath, IconPath;
        public int Glyph;
        public List<RunningWindow> Windows = new List<RunningWindow>();
        public bool Separator;
        public Action Click;
        public FrameworkElement View;
        public ScaleTransform Scale;
        public double Current = 1;
        public double BaseCenter;
    }

    public class DockWindow : OverlayWindow
    {
        readonly Grid root = new Grid();
        readonly Grid holder = new Grid();
        readonly Grid glass = new Grid();
        readonly Border plate = new Border();
        DockItem tipItem;
        TimeSpan lastFrame;
        bool built, scanning;
        double strength;
        List<RunningWindow> scanned;
        readonly StackPanel panel = new StackPanel();
        readonly Border tip = new Border();
        readonly TextBlock tipText;
        readonly TranslateTransform slide = new TranslateTransform();
        readonly DispatcherTimer refresh = new DispatcherTimer();
        List<DockItem> items = new List<DockItem>();
        string signature = "";
        bool hovering, animating, shown = true, menuOpen, reserved;
        double mouseX;
        Point dragStart;
        DockItem pressed;
        const uint AppBarMessage = 0x8001;

        Settings S { get { return App.Settings; } }
        double Cell { get { return S.IconSize + 10; } }

        public DockWindow()
        {
            Theme.Resources();
            panel.Orientation = Orientation.Horizontal;
            panel.HorizontalAlignment = HorizontalAlignment.Center;
            panel.VerticalAlignment = VerticalAlignment.Bottom;

            glass.HorizontalAlignment = HorizontalAlignment.Center;
            glass.VerticalAlignment = VerticalAlignment.Bottom;
            plate.BorderThickness = new Thickness(1.3);
            UseLayoutRounding = false;

            tipText = Theme.Label("", 12.5, Brushes.White);
            tip.Child = tipText;
            tip.Background = Theme.Brush("#EE1C1F27");
            tip.CornerRadius = new CornerRadius(8);
            tip.Padding = new Thickness(10, 4, 10, 5);
            tip.HorizontalAlignment = HorizontalAlignment.Left;
            tip.VerticalAlignment = VerticalAlignment.Top;
            tip.Visibility = Visibility.Hidden;
            tip.IsHitTestVisible = false;

            holder.Children.Add(glass);
            holder.Children.Add(panel);
            holder.RenderTransform = slide;
            root.Children.Add(holder);
            root.Children.Add(tip);
            Content = root;

            AllowDrop = true;
            DragEnter += delegate(object o, DragEventArgs e) { SafeEffect(e); };
            DragOver += delegate(object o, DragEventArgs e) { SafeEffect(e); };
            Drop += OnDrop;
            panel.MouseMove += delegate(object o, MouseEventArgs e)
            {
                hovering = true;
                mouseX = e.GetPosition(root).X;
                Animate();
            };
            panel.MouseLeave += delegate { hovering = false; tipItem = null; tip.BeginAnimation(UIElement.OpacityProperty, Fx.To(0, 160)); Animate(); };

            refresh.Interval = TimeSpan.FromMilliseconds(250);
            refresh.Tick += delegate { try { Tick(); } catch (Exception ex) { Log.Write(ex); } };
            SourceInitialized += delegate
            {
                HwndSource.FromHwnd(Handle).AddHook(Hook);
                Reserve();
            };
            Loaded += delegate { Rebuild(true); refresh.Start(); Fx.Appear(root, 70, 600, 0); };
            Closing += delegate { refresh.Stop(); CompositionTarget.Rendering -= Frame; Unreserve(); };
            Layout_();
        }

        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            // Explorer'dan konum degisikligi bildirimi gelirse yeniden yerles.
            if (msg == (int)AppBarMessage && (int)w == 1) Layout_();
            return IntPtr.Zero;
        }

        void Layout_()
        {
            double w = SystemParameters.PrimaryScreenWidth;
            double h = S.IconSize * S.Magnification + S.DockMargin + 70;
            Width = w; Height = h; Left = 0;
            Top = SystemParameters.PrimaryScreenHeight - h;
        }

        void Reserve()
        {
            if (!S.ReserveSpace || S.DockAutoHide) return;
            APPBARDATA d = new APPBARDATA();
            d.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
            d.hWnd = Handle;
            d.uCallbackMessage = AppBarMessage;
            Native.SHAppBarMessage(0, ref d);
            double scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M22;
            int px = (int)((S.IconSize + 22 + S.DockMargin) * scale);
            System.Drawing.Rectangle b = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            d.uEdge = 3;
            d.rc.Left = b.Left; d.rc.Right = b.Right; d.rc.Bottom = b.Bottom; d.rc.Top = b.Bottom - px;
            Native.SHAppBarMessage(2, ref d);
            d.rc.Top = d.rc.Bottom - px;
            Native.SHAppBarMessage(3, ref d);
            reserved = true;
        }

        void Unreserve()
        {
            if (!reserved) return;
            APPBARDATA d = new APPBARDATA();
            d.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
            d.hWnd = Handle;
            Native.SHAppBarMessage(1, ref d);
            reserved = false;
        }

        DateTime hideAt;

        void Tick()
        {
            if (menuOpen) return;
            if (FullScreen.Active)
            {
                // Once asagi kayar, sonra tamamen gizlenir.
                if (shown) { SlideTo(false); hideAt = DateTime.Now.AddMilliseconds(450); }
                else if (DateTime.Now >= hideAt) Visibility = Visibility.Hidden;
                return;
            }
            Visibility = Visibility.Visible;
            KeepOnTop();
            if (S.DockAutoHide)
            {
                Point p = Cursor_();
                double screenH = SystemParameters.PrimaryScreenHeight;
                double half = glass.ActualWidth / 2 + 20;
                bool inX = Math.Abs(p.X - Width / 2) < half;
                if (!shown && inX && p.Y >= screenH - 3) SlideTo(true);
                else if (shown && (!inX || p.Y < screenH - S.IconSize * S.Magnification - S.DockMargin - 30)) SlideTo(false);
            }
            else if (!shown) SlideTo(true);
            if (!animating) Scan();
        }

        void SlideTo(bool show)
        {
            shown = show;
            slide.BeginAnimation(TranslateTransform.YProperty, Fx.To(show ? 0 : S.IconSize + 48 + S.DockMargin, 420));
        }

        // Pencere taramasi arayuzu takmasin diye arka planda yapilir.
        void Scan()
        {
            if (scanning) return;
            scanning = true;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                List<RunningWindow> found = null;
                try { found = RunningWindow.All(); }
                catch (Exception ex) { Log.Write(ex); }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    scanning = false;
                    if (found == null || animating || menuOpen || !IsLoaded) return;
                    scanned = found;
                    Rebuild(false);
                    scanned = null;
                }));
            });
        }

        List<DockItem> Model()
        {
            List<DockItem> list = new List<DockItem>();
            List<RunningWindow> windows = scanned != null ? new List<RunningWindow>(scanned) : RunningWindow.All();
            if (S.ShowStart)
            {
                DockItem st = new DockItem();
                st.Name = "Başlat"; st.Glyph = 0xE71D;
                st.Click = delegate { App.Current_.ToggleStart(); };
                list.Add(st);
            }
            foreach (string path in S.Pinned)
            {
                DockItem it = new DockItem();
                it.PinPath = path; it.IconPath = path; it.Name = Shell.NameOf(path);
                string key = Shell.Key(path);
                it.Windows = windows.FindAll(delegate(RunningWindow w) { return w.Matches(key); });
                windows.RemoveAll(delegate(RunningWindow w) { return w.Matches(key); });
                list.Add(it);
            }
            if (S.ShowRunning && windows.Count > 0)
            {
                DockItem sep = new DockItem(); sep.Separator = true; list.Add(sep);
                Dictionary<string, DockItem> groups = new Dictionary<string, DockItem>();
                windows.Sort(delegate(RunningWindow a, RunningWindow b) { return string.Compare(a.Key, b.Key, StringComparison.Ordinal); });
                foreach (RunningWindow w in windows)
                {
                    DockItem it;
                    if (!groups.TryGetValue(w.Key, out it))
                    {
                        it = new DockItem();
                        it.IconPath = w.IconPath;
                        it.Name = w.Exe != null ? System.IO.Path.GetFileNameWithoutExtension(w.Exe) : w.Title;
                        groups[w.Key] = it;
                        list.Add(it);
                    }
                    it.Windows.Add(w);
                }
            }
            if (S.ShowTrash)
            {
                DockItem sep = new DockItem(); sep.Separator = true; list.Add(sep);
                DockItem t = new DockItem();
                t.Name = "Geri Dönüşüm Kutusu"; t.Glyph = 0xE74D;
                t.Click = delegate { Shell.Open("shell:RecycleBinFolder"); };
                list.Add(t);
            }
            return list;
        }

        public void Rebuild(bool force)
        {
            List<DockItem> model = Model();
            System.Text.StringBuilder sig = new System.Text.StringBuilder();
            foreach (DockItem m in model)
                sig.Append(m.Name).Append('|').Append(m.PinPath).Append('|').Append(m.IconPath).Append('|').Append(m.Windows.Count).Append(';');
            if (!force && sig.ToString() == signature)
            {
                // Gorunum ayni: sadece pencere listelerini guncelle.
                for (int i = 0; i < items.Count && i < model.Count; i++) items[i].Windows = model[i].Windows;
                return;
            }
            signature = sig.ToString();
            Dictionary<string, double> old = new Dictionary<string, double>();
            foreach (DockItem it in items) if (!it.Separator) old[it.PinPath ?? it.IconPath ?? it.Name] = it.Current;
            tipItem = null;
            tip.Opacity = 0;
            items = model;
            panel.Children.Clear();
            double total = 0;
            foreach (DockItem it in items) total += it.Separator ? 17 : Cell;
            double x = (Width - total) / 2;
            foreach (DockItem it in items)
            {
                double w = it.Separator ? 17 : Cell;
                it.BaseCenter = x + w / 2;
                x += w;
                string id = it.Separator ? null : (it.PinPath ?? it.IconPath ?? it.Name);
                double previous = 1;
                bool known = id != null && old.TryGetValue(id, out previous);
                if (known) it.Current = previous;
                it.View = it.Separator ? Separator_() : View(it);
                panel.Children.Add(it.View);
                if (built && id != null && !known) Fx.Appear(it.View, 30, 450, 0);
            }
            panel.Margin = new Thickness(0, 0, 0, S.DockMargin + 4);
            if (!built || force) Glass_();
            built = true;
            glass.BeginAnimation(FrameworkElement.WidthProperty, null);
            double previousWidth = glass.Width;
            glass.Width = total + 18;
            if (!hovering && !double.IsNaN(previousWidth) && previousWidth > 0)
            {
                DoubleAnimation grow = new DoubleAnimation(previousWidth, total + 18, TimeSpan.FromMilliseconds(360));
                grow.EasingFunction = Fx.Ease(EasingMode.EaseOut);
                grow.FillBehavior = FillBehavior.Stop;
                glass.BeginAnimation(FrameworkElement.WidthProperty, grow);
            }
            if (hovering) Animate();
        }

        // Cam plaka katmanlari: neon hale, cam, sivi isik, parlama.
        void Glass_()
        {
            double r = S.DockRadius;
            glass.Children.Clear();
            glass.Height = S.IconSize + 20;
            glass.Margin = new Thickness(0, 0, 0, S.DockMargin);
            if (S.Neon > 0) glass.Children.Add(Glassy.Halo(new CornerRadius(r), S.Neon));
            plate.Background = Fx.Glass(Theme.Parse(S.LightTheme ? "#E9EBF5" : "#10121C"), S.DockOpacity);
            plate.BorderBrush = Fx.Neon(0.25 + S.Neon * 0.55);
            plate.CornerRadius = new CornerRadius(r);
            glass.Children.Add(plate);
            glass.Children.Add(Fx.Liquid(r, 0.20));
            glass.Children.Add(Fx.Sheen(r));
            Border streak = Glassy.Streak();
            streak.CornerRadius = new CornerRadius(r);
            glass.Children.Add(streak);
        }

        FrameworkElement Separator_()
        {
            Rectangle r = new Rectangle();
            r.Width = 1; r.Height = S.IconSize * 0.75;
            r.Fill = Theme.Brush("#55888E9E");
            r.Margin = new Thickness(8, 0, 8, 10);
            r.VerticalAlignment = VerticalAlignment.Bottom;
            return r;
        }

        FrameworkElement View(DockItem it)
        {
            Grid g = new Grid();
            g.Width = Cell; g.Height = S.IconSize + 12;
            g.Background = Brushes.Transparent;
            g.VerticalAlignment = VerticalAlignment.Bottom;
            g.Cursor = System.Windows.Input.Cursors.Hand;

            FrameworkElement face;
            ImageSource src = it.Glyph == 0 ? Native.Icon(it.IconPath) : null;
            if (it.Name == "Başlat" && it.PinPath == null && it.IconPath == null)
            {
                face = Fx.Logo(S.IconSize);
            }
            else if (src != null)
            {
                Image img = new Image();
                img.Source = src;
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                img.CacheMode = new BitmapCache(Math.Max(1, S.Magnification) * 1.25);
                face = img;
            }
            else
            {
                Border b = new Border();
                b.CornerRadius = new CornerRadius(S.IconSize * 0.24);
                b.Background = new LinearGradientBrush(Theme.Parse(S.Accent), Theme.Parse("#3B3F55"), 60);
                if (it.Glyph != 0) b.Child = Theme.Glyph(it.Glyph, S.IconSize * 0.46, Brushes.White);
                else
                {
                    TextBlock t = Theme.Label(it.Name.Length > 0 ? it.Name.Substring(0, 1).ToUpper() : "?", S.IconSize * 0.46, Brushes.White);
                    t.HorizontalAlignment = HorizontalAlignment.Center;
                    b.Child = t;
                }
                face = b;
            }
            face.Width = face.Height = S.IconSize;
            face.VerticalAlignment = VerticalAlignment.Top;
            g.Children.Add(face);

            if (it.Windows.Count > 0)
            {
                Rectangle dot = new Rectangle();
                dot.Width = it.Windows.Count > 1 ? 14 : 5; dot.Height = 5;
                dot.RadiusX = dot.RadiusY = 2.5;
                dot.Fill = Fx.Neon(1);
                                dot.VerticalAlignment = VerticalAlignment.Bottom;
                g.Children.Add(dot);
            }

            it.Scale = new ScaleTransform(it.Current, it.Current);
            g.LayoutTransform = it.Scale;

            g.MouseEnter += delegate { ShowTip(it); };
            g.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { pressed = it; dragStart = e.GetPosition(this); };
            g.MouseMove += delegate(object o, MouseEventArgs e)
            {
                if (pressed != it || it.PinPath == null || e.LeftButton != MouseButtonState.Pressed) return;
                if (Math.Abs(e.GetPosition(this).X - dragStart.X) < 8) return;
                pressed = null;
                DragDrop.DoDragDrop(g, new DataObject("NotchDockPin", it.PinPath), DragDropEffects.Move);
            };
            g.MouseLeftButtonUp += delegate
            {
                if (pressed != it) return;
                pressed = null;
                Activate_(it);
            };
            g.MouseDown += delegate(object o, MouseButtonEventArgs e)
            {
                if (e.ChangedButton == MouseButton.Middle && it.IconPath != null) Shell.Open(it.IconPath);
            };
            g.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e) { Menu_(it); e.Handled = true; };
            return g;
        }

        void Activate_(DockItem it)
        {
            if (it.Click != null) { it.Click(); return; }
            if (it.Windows.Count == 0) { Bounce(it); Shell.Open(it.IconPath); return; }
            IntPtr fg = Native.GetForegroundWindow();
            int i = it.Windows.FindIndex(delegate(RunningWindow w) { return w.Handle == fg; });
            if (i < 0) it.Windows[0].Activate();
            else if (it.Windows.Count == 1) it.Windows[0].Minimize();
            else it.Windows[(i + 1) % it.Windows.Count].Activate();
        }

        void Bounce(DockItem it)
        {
            TranslateTransform t = new TranslateTransform();
            it.View.RenderTransform = t;
            DoubleAnimation a = new DoubleAnimation(0, -18, TimeSpan.FromMilliseconds(220));
            a.AutoReverse = true;
            a.RepeatBehavior = new RepeatBehavior(2);
            a.EasingFunction = new QuadraticEase();
            t.BeginAnimation(TranslateTransform.YProperty, a);
        }

        void Menu_(DockItem it)
        {
            ContextMenu m = new ContextMenu();
            foreach (RunningWindow w in it.Windows)
            {
                RunningWindow win = w;
                m.Items.Add(Theme.Item(win.Title, delegate { win.Activate(); }));
            }
            if (it.IconPath != null) m.Items.Add(Theme.Item("Yeni pencere aç", delegate { Shell.Open(it.IconPath); }));
            if (it.PinPath != null)
            {
                m.Items.Add(Theme.Item("Sola taşı", delegate { Move(it.PinPath, -1); }));
                m.Items.Add(Theme.Item("Sağa taşı", delegate { Move(it.PinPath, 1); }));
                m.Items.Add(Theme.Item("Dock'tan kaldır", delegate { S.Pinned.Remove(it.PinPath); Changed(); }));
            }
            else if (it.IconPath != null)
                m.Items.Add(Theme.Item("Dock'a sabitle", delegate { S.Pinned.Add(it.IconPath); Changed(); }));
            if (it.Windows.Count > 0)
                m.Items.Add(Theme.Item("Kapat", delegate { foreach (RunningWindow w in it.Windows) w.Close(); }));
            m.Items.Add(Theme.Item("Burxk ayarları", delegate { App.Current_.OpenSettings(); }));
            m.Items.Add(Theme.Item("Burxk Customizing'den çık", delegate { App.Current_.Quit(); }));
            menuOpen = true;
            tip.Visibility = Visibility.Hidden;
            m.Closed += delegate { menuOpen = false; };
            Native.SetForegroundWindow(Handle);
            m.IsOpen = true;
        }

        void Move(string path, int dir)
        {
            int i = S.Pinned.IndexOf(path), j = i + dir;
            if (i < 0 || j < 0 || j >= S.Pinned.Count) return;
            S.Pinned.RemoveAt(i);
            S.Pinned.Insert(j, path);
            Changed();
        }

        void Changed() { S.Save(); Rebuild(true); }

        void OnDrop(object o, DragEventArgs e)
        {
            SafeEffect(e);
            double x = e.GetPosition(root).X;
            int index = 0;
            foreach (DockItem it in items)
                if (it.PinPath != null && x > it.BaseCenter) index++;
            if (e.Data.GetDataPresent("NotchDockPin"))
            {
                string p = (string)e.Data.GetData("NotchDockPin");
                int old = S.Pinned.IndexOf(p);
                if (old < 0) return;
                S.Pinned.RemoveAt(old);
                S.Pinned.Insert(Math.Min(index, S.Pinned.Count), p);
            }
            else if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                foreach (string f in (string[])e.Data.GetData(DataFormats.FileDrop))
                    if (!S.Pinned.Contains(f)) S.Pinned.Insert(Math.Min(index++, S.Pinned.Count), f);
            }
            Changed();
        }

        void ShowTip(DockItem it)
        {
            tipItem = it;
            tipText.Text = it.Name;
            tip.BorderBrush = Fx.Neon(0.7);
            tip.BorderThickness = new Thickness(1);
            tip.Visibility = Visibility.Visible;
            tip.BeginAnimation(UIElement.OpacityProperty, Fx.To(1, 180));
            PlaceTip();
            Animate();
        }

        void PlaceTip()
        {
            if (tipItem == null || !tipItem.View.IsDescendantOf(root)) return;
            tip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Point c = tipItem.View.TranslatePoint(new Point(Cell / 2, 0), root);
            double left = c.X - (tip.DesiredSize.Width - tip.Margin.Left - tip.Margin.Right) / 2;
            double top = Height - S.DockMargin - S.IconSize * S.Magnification - 50;
            tip.Margin = new Thickness(Math.Max(4, left), Math.Max(0, top), 0, 0);
        }

        void Animate()
        {
            if (animating) return;
            animating = true;
            lastFrame = TimeSpan.Zero;
            CompositionTarget.Rendering += Frame;
        }

        // macOS tarzi buyutme: imlece yakinliga gore yumusak olcekleme.
        void Frame(object o, EventArgs e)
        {
            // Kare hizindan bagimsiz yumusatma.
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            if (now == lastFrame) return;
            double dt = lastFrame == TimeSpan.Zero ? 1.0 / 60 : Math.Min(0.05, (now - lastFrame).TotalSeconds);
            lastFrame = now;
            double k = 1 - Math.Exp(-dt * 17);
            // Buyutme gucu yavasca acilip kapanir; ani sicrama olmaz.
            double wanted = hovering ? 1 : 0;
            strength += (wanted - strength) * (1 - Math.Exp(-dt * 9));
            if (Math.Abs(wanted - strength) < 0.004) strength = wanted;
            bool settled = strength == wanted;
            double range = Cell * 2.6;
            double width = 18;
            foreach (DockItem it in items)
            {
                if (it.Separator) { width += 17; continue; }
                double target = 1;
                if (strength > 0)
                {
                    double d = Math.Abs(mouseX - it.BaseCenter);
                    if (d < range) target = 1 + strength * (S.Magnification - 1) * (Math.Cos(d / range * Math.PI) + 1) / 2;
                }
                it.Current += (target - it.Current) * k;
                if (Math.Abs(target - it.Current) < 0.003) it.Current = target;
                else settled = false;
                it.Scale.ScaleX = it.Scale.ScaleY = it.Current;
                width += Cell * it.Current;
            }
            glass.BeginAnimation(FrameworkElement.WidthProperty, null);
            glass.Width = width;
            PlaceTip();
            if (settled)
            {
                animating = false;
                CompositionTarget.Rendering -= Frame;
            }
        }
    }
}
