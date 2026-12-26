using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;

namespace NotchDock
{
    public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

    // Tek basina Windows tusuna basilinca kendi menumuzu acar; Win+X kisayollari aynen calisir.
    public static class WinKeyHook
    {
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

        static IntPtr hook;
        static readonly HookProc proc = Callback;
        static bool down, alone;

        public static void Set(bool enabled)
        {
            if (enabled && hook == IntPtr.Zero) hook = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
            else if (!enabled && hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; down = false; }
        }

        static IntPtr Callback(int code, IntPtr w, IntPtr l)
        {
            try
            {
                if (code >= 0 && (Marshal.ReadInt32(l, 8) & 0x10) == 0) // enjekte tuslari yok say
                {
                    int vk = Marshal.ReadInt32(l);
                    int msg = (int)w;
                    bool win = vk == 0x5B || vk == 0x5C;
                    if (msg == 0x100 || msg == 0x104)
                    {
                        if (win) { if (!down) { down = true; alone = true; } }
                        else alone = false;
                    }
                    else if (win && (msg == 0x101 || msg == 0x105))
                    {
                        bool open = down && alone && !App.FullScreenActive();
                        down = false;
                        if (open)
                        {
                            // Araya bos bir tus koy ki Windows kendi Baslat menusunu acmasin.
                            Native.Keys(0xE8);
                            Native.keybd_event((byte)vk, 0, 3, UIntPtr.Zero);
                            Application.Current.Dispatcher.BeginInvoke(new Action(delegate { App.Current_.ToggleStart(); }));
                            return (IntPtr)1;
                        }
                    }
                }
            }
            catch (Exception ex) { Log.Write(ex); }
            return CallNextHookEx(hook, code, w, l);
        }
    }

    public class StartMenu : Window
    {
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

        readonly TextBox search = new TextBox();
        readonly StackPanel body = new StackPanel();
        readonly ScrollViewer scroll = new ScrollViewer();
        string firstResult;
        bool closing, menuOpen;

        Settings S { get { return App.Settings; } }

        public StartMenu()
        {
            Title = "Burxk Başlat";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            Theme.Resources();

            double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
            double bottom = S.DockEnabled ? S.IconSize + S.DockMargin + 26 : 12;
            Width = 672;
            Height = Math.Min(700, sh - bottom - 20);
            Left = (sw - Width) / 2;
            Top = sh - bottom - Height;

            Grid root = new Grid();
            root.Margin = new Thickness(16);

            Border glow = new Border();
            glow.CornerRadius = new CornerRadius(26);
            glow.Background = Theme.Brush("#FF0C0E16");
            glow.Effect = Fx.Glow(Theme.Parse(S.Accent), 28, S.Neon);
            root.Children.Add(glow);

            // Buzlu cam: duvar kagidi bulaniklastirilip renklendirilir.
            Grid back = new Grid();
            Fx.Round(back, 26);
            ImageSource wall = WallpaperThumb();
            if (wall != null)
            {
                Image img = new Image();
                img.Source = wall; img.Stretch = Stretch.UniformToFill;
                img.Margin = new Thickness(-40);
                BlurEffect blur = new BlurEffect();
                blur.Radius = 48;
                img.Effect = blur;
                img.CacheMode = new BitmapCache(0.5);
                back.Children.Add(img);
            }
            Border tint = new Border();
            tint.Background = Fx.Glass(Theme.Parse(S.LightTheme ? "#E4E6F0" : "#0D0F18"), 0.84);
            back.Children.Add(tint);
            back.Children.Add(Fx.Liquid(26, 0.16));
            root.Children.Add(back);

            Border edge = new Border();
            edge.CornerRadius = new CornerRadius(26);
            edge.BorderThickness = new Thickness(1.3);
            edge.BorderBrush = Fx.Neon(0.75);
            edge.IsHitTestVisible = false;
            root.Children.Add(edge);

            DockPanel main = new DockPanel();
            main.Margin = new Thickness(24, 20, 24, 16);

            Grid searchBox = new Grid();
            Border sbg = new Border();
            sbg.CornerRadius = new CornerRadius(16);
            sbg.Background = Theme.Brush(S.LightTheme ? "#CCFFFFFF" : "#66000000");
            sbg.BorderBrush = Fx.Neon(0.5); sbg.BorderThickness = new Thickness(1);
            searchBox.Children.Add(sbg);
            TextBlock mag = Theme.Glyph(0xE721, 15, Theme.Dim);
            mag.HorizontalAlignment = HorizontalAlignment.Left;
            mag.Margin = new Thickness(16, 0, 0, 0);
            searchBox.Children.Add(mag);
            TextBlock hint = Theme.Label("Uygulama ara, Enter ile aç", 14, Theme.Dim);
            hint.Margin = new Thickness(46, 0, 0, 0);
            hint.IsHitTestVisible = false;
            searchBox.Children.Add(hint);
            search.Background = Brushes.Transparent; search.BorderThickness = new Thickness(0);
            search.Foreground = Theme.Text; search.CaretBrush = Theme.Text;
            search.FontSize = 15; search.FontFamily = Theme.UiFont;
            search.Margin = new Thickness(42, 11, 14, 11);
            searchBox.Children.Add(search);
            DockPanel.SetDock(searchBox, Dock.Top);
            main.Children.Add(searchBox);

            FrameworkElement footer = Footer();
            DockPanel.SetDock(footer, Dock.Bottom);
            main.Children.Add(footer);

            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            scroll.Margin = new Thickness(0, 14, 0, 10);
            scroll.Content = body;
            main.Children.Add(scroll);
            root.Children.Add(main);
            Content = root;

            search.TextChanged += delegate
            {
                hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
                Fill();
            };
            PreviewKeyDown += delegate(object o, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { Dismiss(); e.Handled = true; }
                else if (e.Key == Key.Enter && firstResult != null) { Launch(firstResult); e.Handled = true; }
            };
            Deactivated += delegate { if (!menuOpen) Dismiss(); };
            Closing += delegate { closing = true; };
            Loaded += delegate
            {
                Fill();
                Fx.Appear(root, 36, 380, 0);
                Focus_();
            };
        }

        void Focus_()
        {
            IntPtr h = new WindowInteropHelper(this).Handle;
            uint pid;
            uint other = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
            uint mine = GetCurrentThreadId();
            Native.Keys(0xE8);
            if (other != mine) AttachThreadInput(mine, other, true);
            Native.SetForegroundWindow(h);
            if (other != mine) AttachThreadInput(mine, other, false);
            Activate();
            search.Focus();
        }

        public void Dismiss()
        {
            if (closing) return;
            closing = true;
            Dispatcher.BeginInvoke(new Action(Close));
        }

        static ImageSource WallpaperThumb()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
                {
                    string path = k == null ? null : k.GetValue("WallPaper") as string;
                    if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return null;
                    BitmapImage b = new BitmapImage();
                    b.BeginInit();
                    b.CacheOption = BitmapCacheOption.OnLoad;
                    b.DecodePixelWidth = 160;
                    b.UriSource = new Uri(path);
                    b.EndInit();
                    return b;
                }
            }
            catch (Exception ex) { Log.Write(ex); return null; }
        }

        void Launch(string path) { Dismiss(); Shell.Open(path); }

        TextBlock Heading(string text)
        {
            TextBlock t = Theme.Label(text, 12, Theme.Dim);
            t.FontWeight = FontWeights.SemiBold;
            t.Margin = new Thickness(6, 6, 0, 6);
            return t;
        }

        static Image LazyIcon(string path, double size)
        {
            Image img = new Image();
            img.Width = img.Height = size;
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            img.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate { img.Source = Native.Icon(path); }));
            return img;
        }

        void Context(FrameworkElement target, string path)
        {
            target.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e)
            {
                e.Handled = true;
                ContextMenu m = new ContextMenu();
                bool start = S.StartPinned.Contains(path);
                m.Items.Add(Theme.Item(start ? "Başlat'tan kaldır" : "Başlat'a sabitle", delegate
                {
                    if (start) S.StartPinned.Remove(path); else S.StartPinned.Add(path);
                    S.Save(); Fill();
                }));
                if (!S.Pinned.Contains(path))
                    m.Items.Add(Theme.Item("Dock'a sabitle", delegate { S.Pinned.Add(path); S.Save(); }));
                menuOpen = true;
                m.Closed += delegate { menuOpen = false; };
                m.IsOpen = true;
            };
        }

        void Fill()
        {
            body.Children.Clear();
            firstResult = null;
            scroll.ScrollToTop();
            string q = search.Text.Trim();
            System.Globalization.CompareInfo compare = System.Globalization.CultureInfo.CurrentCulture.CompareInfo;

            if (q.Length == 0)
            {
                List<string> pins = S.StartPinned.Count > 0 ? S.StartPinned : S.Pinned;
                if (pins.Count > 0)
                {
                    body.Children.Add(Heading("SABİTLENENLER  ·  sağ tıkla düzenle"));
                    WrapPanel grid = new WrapPanel();
                    int n = 0;
                    foreach (string p in pins)
                    {
                        string path = p;
                        StackPanel cell = new StackPanel();
                        cell.Children.Add(LazyIcon(path, 40));
                        TextBlock name = Theme.Label(Shell.NameOf(path), 11.5, Theme.Text);
                        name.HorizontalAlignment = HorizontalAlignment.Center;
                        name.TextTrimming = TextTrimming.CharacterEllipsis;
                        name.Margin = new Thickness(0, 6, 0, 0);
                        cell.Children.Add(name);
                        Border b = Theme.Button(cell, Brushes.Transparent, Theme.Brush("#2AFFFFFF"), delegate { Launch(path); });
                        b.Width = 96; b.Height = 82; b.CornerRadius = new CornerRadius(16);
                        b.Padding = new Thickness(6, 10, 6, 6);
                        Context(b, path);
                        grid.Children.Add(b);
                        Fx.Appear(b, 14, 320, Math.Min(n++, 14) * 18);
                    }
                    body.Children.Add(grid);
                }
                body.Children.Add(Heading("TÜM UYGULAMALAR"));
            }

            WrapPanel all = new WrapPanel();
            foreach (KeyValuePair<string, string> a in Shell.Apps())
            {
                if (q.Length > 0 && compare.IndexOf(a.Key, q, System.Globalization.CompareOptions.IgnoreCase) < 0) continue;
                string path = a.Value;
                if (firstResult == null && q.Length > 0) firstResult = path;
                DockPanel row = new DockPanel();
                Image icon = LazyIcon(path, 24);
                icon.Margin = new Thickness(0, 0, 10, 0);
                row.Children.Add(icon);
                TextBlock t = Theme.Label(a.Key, 13, Theme.Text);
                t.TextTrimming = TextTrimming.CharacterEllipsis;
                row.Children.Add(t);
                Brush normal = firstResult == path ? Theme.Brush("#33FFFFFF") : Brushes.Transparent;
                Border b = Theme.Button(row, normal, Theme.Brush("#2AFFFFFF"), delegate { Launch(path); });
                b.Width = 292;
                Context(b, path);
                all.Children.Add(b);
            }
            body.Children.Add(all);

            if (q.Length > 0)
            {
                Border web = Theme.Button(Theme.Label("Web'de ara: " + q, 13, Theme.Text), Theme.Brush("#22FFFFFF"), Theme.Brush("#44FFFFFF"),
                    delegate { Launch("https://www.bing.com/search?q=" + Uri.EscapeDataString(q)); });
                web.Margin = new Thickness(0, 10, 0, 0);
                body.Children.Add(web);
            }
        }

        FrameworkElement Footer()
        {
            DockPanel d = new DockPanel();
            StackPanel power = new StackPanel();
            power.Orientation = Orientation.Horizontal;
            DockPanel.SetDock(power, Dock.Right);
            power.Children.Add(Small(0xE72E, "Kilitle", delegate { Dismiss(); Native.LockWorkStation(); }));
            power.Children.Add(Small(0xE708, "Uyku", delegate { Dismiss(); WF.Application.SetSuspendState(WF.PowerState.Suspend, false, false); }));
            power.Children.Add(Small(0xF3B1, "Oturumu kapat", delegate { Power("Oturum kapatılsın mı?", "/l"); }));
            power.Children.Add(Small(0xE777, "Yeniden başlat", delegate { Power("Bilgisayar yeniden başlatılsın mı?", "/r /t 0"); }));
            power.Children.Add(Small(0xE7E8, "Kapat", delegate { Power("Bilgisayar kapatılsın mı?", "/s /t 0"); }));
            d.Children.Add(power);

            StackPanel left = new StackPanel();
            left.Orientation = Orientation.Horizontal;
            left.Children.Add(Fx.Logo(26));
            TextBlock user = Theme.Label(Environment.UserName, 13, Theme.Text);
            user.Margin = new Thickness(10, 0, 12, 0);
            user.MaxWidth = 130; user.TextTrimming = TextTrimming.CharacterEllipsis;
            left.Children.Add(user);
            left.Children.Add(Small(0xE8B7, "Belgeler", delegate { Launch(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)); }));
            left.Children.Add(Small(0xE896, "İndirilenler", delegate { Launch("shell:Downloads"); }));
            left.Children.Add(Small(0xE91B, "Resimler", delegate { Launch(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)); }));
            left.Children.Add(Small(0xE7F8, "Windows ayarları", delegate { Launch("ms-settings:"); }));
            left.Children.Add(Small(0xE713, "Burxk ayarları", delegate { Dismiss(); App.Current_.OpenSettings(); }));
            d.Children.Add(left);
            return d;
        }

        Border Small(int glyph, string tip, Action click)
        {
            Border b = Theme.Button(Theme.Glyph(glyph, 15, Theme.Text), Brushes.Transparent, Theme.Brush("#33FFFFFF"), click);
            b.Width = 36; b.Height = 34; b.Padding = new Thickness(0);
            b.ToolTip = tip;
            return b;
        }

        void Power(string question, string args)
        {
            Dismiss();
            Dispatcher.CurrentDispatcher.BeginInvoke(new Action(delegate
            {
                if (MessageBox.Show(question, App.Brand, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                ProcessStartInfo i = new ProcessStartInfo("shutdown.exe", args);
                i.UseShellExecute = false; i.CreateNoWindow = true;
                Process.Start(i);
            }));
        }
    }
}
