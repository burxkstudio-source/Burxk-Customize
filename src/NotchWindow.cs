using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace NotchDock
{
    public class NotchWindow : OverlayWindow
    {
        const double OpenWidth = 620, WindowW = 780, ClosedHeight = 32;
        readonly Grid layers = new Grid();
        readonly Grid stage = new Grid();
        readonly TranslateTransform lift = new TranslateTransform();
        NotchFx fx;
        bool hidden, peeking;
        DateTime peekSince = DateTime.MinValue, timerSeen = DateTime.MinValue;
        double timerTotal = 1;
        int missed;
        bool timeUp;
        readonly Canvas drops = new Canvas();
        readonly System.Windows.Shapes.Path neck = new System.Windows.Shapes.Path();
        readonly Border bubble = new Border();
        readonly TextBlock bubbleIcon, bubbleText;
        readonly Grid glow = new Grid();
        readonly Image backdrop = Glassy.Backdrop(22);
        readonly Border tint = new Border();
        Grid glassLayers;
        TextBlock badge;
        readonly Slider light = new Slider();
        DockPanel lightRow;
        Grid liquid;
        Tile wifi, bluetooth, sound, mic, dark, awake, timer;

        // damla durumu
        double drop, speed, textWidth;
        bool dropping;
        TimeSpan lastFrame;
        DateTime showUntil = DateTime.MinValue, nextDrip = DateTime.Now.AddSeconds(20), radiosRead = DateTime.MinValue;
        float lastVolume = -1;
        bool lastMute, radiosBusy;
        WF.PowerLineStatus lastPower = WF.SystemInformation.PowerStatus.PowerLineStatus;
        readonly Border shape = new Border();
        readonly Grid small = new Grid();
        readonly StackPanel big = new StackPanel();
        readonly TextBlock smallTime, smallBattery, bigTime, bigDate, cpuText, ramText, batteryText;
        readonly Slider volume = new Slider();
        TextBlock muteGlyph;
        readonly Rectangle cpuBar = new Rectangle(), ramBar = new Rectangle();
        readonly WrapPanel shelf = new WrapPanel();
        readonly DispatcherTimer tick = new DispatcherTimer();
        readonly DispatcherTimer closeDelay = new DispatcherTimer();
        bool open, updating, dragging, menuOpen;
        long lastIdle, lastTotal;
        int counter;

        Settings S { get { return App.Settings; } }

        public NotchWindow()
        {
            Theme.Resources();
            Width = WindowW; Height = 500;
            Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;
            Top = 0;

            Brush white = Brushes.White, dim = Theme.Brush("#8D93A3");

            shape.Background = Fx.Glass(Color.FromRgb(8, 10, 20), 0.80);
            shape.BorderBrush = Fx.Neon(0.25 + S.Neon * 0.6);
            shape.BorderThickness = new Thickness(1, 0, 1, 1);
            shape.CornerRadius = new CornerRadius(0, 0, 18, 18);
            shape.Width = S.NotchWidth; shape.Height = ClosedHeight;
            shape.HorizontalAlignment = HorizontalAlignment.Center;
            shape.VerticalAlignment = VerticalAlignment.Top;
            shape.ClipToBounds = true;

            smallTime = Theme.Label("", 13, white);
            smallTime.FontWeight = FontWeights.SemiBold;
            smallTime.Margin = new Thickness(18, 0, 0, 0);
            smallBattery = Theme.Label("", 12, dim);
            smallBattery.HorizontalAlignment = HorizontalAlignment.Right;
            smallBattery.Margin = new Thickness(0, 0, 18, 0);
            small.Height = ClosedHeight;
            small.VerticalAlignment = VerticalAlignment.Top;
            small.Children.Add(smallTime);
            small.Children.Add(smallBattery);
            badge = Theme.Label("", 11, Fx.Neon(1));
            badge.HorizontalAlignment = HorizontalAlignment.Center;
            small.Children.Add(badge);

            // Ust satir: saat + medya
            big.Width = OpenWidth - 36;
            big.VerticalAlignment = VerticalAlignment.Top;
            big.HorizontalAlignment = HorizontalAlignment.Center;
            big.Margin = new Thickness(0, 10, 0, 0);
            big.Visibility = Visibility.Collapsed;

            Grid top = new Grid();
            StackPanel clock = new StackPanel();
            clock.HorizontalAlignment = HorizontalAlignment.Left;
            bigTime = Theme.Label("", 34, white);
            bigTime.FontWeight = FontWeights.Light;
            bigDate = Theme.Label("", 12, dim);
            clock.Children.Add(bigTime);
            clock.Children.Add(bigDate);
            top.Children.Add(clock);
            StackPanel media = Row();
            media.HorizontalAlignment = HorizontalAlignment.Right;
            media.Children.Add(Round(0xE892, "Önceki", delegate { Native.Keys(0xB1); }));
            media.Children.Add(Round(0xE768, "Oynat / duraklat", delegate { Native.Keys(0xB3); }));
            media.Children.Add(Round(0xE893, "Sonraki", delegate { Native.Keys(0xB0); }));
            top.Children.Add(media);
            big.Children.Add(top);

            // Kutucuklar
            UniformGrid tiles = new UniformGrid();
            tiles.Columns = 4;
            tiles.Margin = new Thickness(-4, 10, -4, 0);
            wifi = AddTile(tiles, 0xE701, "Wi-Fi", "Sağ tık: ağ listesi", delegate { Radios.Toggle("WiFi"); radiosBusy = true; });
            wifi.View.MouseRightButtonUp += delegate { Shell.Open("ms-availablenetworks:"); };
            bluetooth = AddTile(tiles, 0xE702, "Bluetooth", "Sağ tık: cihazlar", delegate { Radios.Toggle("Bluetooth"); radiosBusy = true; });
            bluetooth.View.MouseRightButtonUp += delegate { Shell.Open("ms-settings:bluetooth"); };
            sound = AddTile(tiles, 0xE767, "Ses", "Sesi aç / kapat", delegate { Audio.Muted = !Audio.Muted; UpdateVolume(); UpdateTiles(); });
            mic = AddTile(tiles, 0xE720, "Mikrofon", "Mikrofonu sustur", delegate { Audio.MicMuted = !Audio.MicMuted; UpdateTiles(); });
            dark = AddTile(tiles, 0xE708, "Koyu tema", "Windows koyu / açık tema", delegate { Extras.WindowsDark = !Extras.WindowsDark; UpdateTiles(); });
            awake = AddTile(tiles, 0xEC32, "Uyanık tut", "Ekran ve bilgisayar uyumasın", delegate { Extras.KeepAwake = !Extras.KeepAwake; UpdateTiles(); });
            timer = AddTile(tiles, 0xE916, "Zamanlayıcı", "Süre seç", delegate { TimerMenu(); });
            AddTile(tiles, 0xE722, "Ekran al", "Ekran görüntüsü", delegate { Native.Keys(0x5B, 0x10, 0x53); }).State.Text = "Kırp";
            big.Children.Add(tiles);

            // Ses
            DockPanel vol = new DockPanel();
            vol.Margin = new Thickness(0, 10, 0, 0);
            muteGlyph = Theme.Glyph(0xE767, 16, white);
            Border mute = Theme.Button(muteGlyph, Brushes.Transparent, Theme.Brush("#2A2D36"), delegate { Audio.Muted = !Audio.Muted; UpdateVolume(); });
            DockPanel.SetDock(mute, Dock.Left);
            vol.Children.Add(mute);
            volume.Minimum = 0; volume.Maximum = 100;
            volume.Margin = new Thickness(8, 0, 0, 0);
            volume.VerticalAlignment = VerticalAlignment.Center;
            volume.ValueChanged += delegate { if (!updating) Audio.Volume = (float)(volume.Value / 100); };
            vol.Children.Add(volume);
            big.Children.Add(vol);

            // Parlaklik (destekleniyorsa)
            lightRow = new DockPanel();
            lightRow.Margin = new Thickness(0, 4, 0, 0);
            TextBlock sun = Theme.Glyph(0xE706, 16, white);
            sun.Width = 40;
            DockPanel.SetDock(sun, Dock.Left);
            lightRow.Children.Add(sun);
            light.Minimum = 0; light.Maximum = 100;
            light.Margin = new Thickness(8, 0, 0, 0);
            light.ValueChanged += delegate { if (!updating) Brightness.Set((int)light.Value); };
            lightRow.Children.Add(light);
            lightRow.Visibility = Visibility.Collapsed;
            big.Children.Add(lightRow);

            // Sistem
            StackPanel stats = Row();
            stats.Margin = new Thickness(4, 8, 0, 0);
            cpuText = Theme.Label("CPU", 11.5, dim);
            ramText = Theme.Label("RAM", 11.5, dim);
            batteryText = Theme.Label("", 11.5, dim);
            stats.Children.Add(Meter(cpuText, cpuBar));
            stats.Children.Add(Meter(ramText, ramBar));
            stats.Children.Add(batteryText);
            big.Children.Add(stats);

            // Hizli islemler
            StackPanel quick = Row();
            quick.HorizontalAlignment = HorizontalAlignment.Center;
            quick.Margin = new Thickness(0, 10, 0, 0);
            quick.Children.Add(Round(0xE9E9, "Hızlı ayarlar (Wi-Fi, Bluetooth)", delegate { Native.Keys(0x5B, 0x41); }));
            quick.Children.Add(Round(0xEA8F, "Bildirimler", delegate { Expand(false); App.Current_.ToggleNotifications(); }));
            quick.Children.Add(Round(0xE774, "Ağ ve internet ayarları", delegate { Shell.Open("ms-settings:network"); }));
            quick.Children.Add(Round(0xE91B, "Sonraki duvar kağıdı", delegate { Wallpaper.Next(); }));
            quick.Children.Add(Round(0xE72E, "Kilitle", delegate { Native.LockWorkStation(); }));
            quick.Children.Add(Round(0xE713, "Ayarlar", delegate { App.Current_.OpenSettings(); }));
            big.Children.Add(quick);

            // Dosya rafi
            Border tray = new Border();
            tray.Margin = new Thickness(0, 10, 0, 0);
            tray.CornerRadius = new CornerRadius(12);
            tray.Background = Theme.Brush("#15171D");
            tray.Height = 52;
            tray.Child = shelf;
            big.Children.Add(tray);

            Grid content = new Grid();
            Glassy.RoundBottom(content, 28);
            glassLayers = new Grid();
            glassLayers.Children.Add(backdrop);
            tint.Background = Fx.Glass(Color.FromRgb(10, 12, 24), 0.62);
            glassLayers.Children.Add(tint);
            liquid = Fx.Liquid(26, 0.18);
            glassLayers.Children.Add(liquid);
            glassLayers.Children.Add(Glassy.Streak());
            glassLayers.Visibility = Visibility.Collapsed;
            content.Children.Add(glassLayers);
            content.Children.Add(small);
            content.Children.Add(big);
            shape.Child = content;

            // Neon hale ayri katmanda.
            glow.HorizontalAlignment = HorizontalAlignment.Center;
            glow.VerticalAlignment = VerticalAlignment.Top;
            glow.SetBinding(FrameworkElement.WidthProperty, new Binding("Width") { Source = shape });
            glow.SetBinding(FrameworkElement.HeightProperty, new Binding("Height") { Source = shape });
            glow.Children.Add(Glassy.Halo(new CornerRadius(0, 0, 22, 22), S.Neon));

            // Kopan damla, notch'un arkasindan cikar.
            neck.Fill = Theme.Brush("#FF05060C");
            bubble.Height = 28;
            bubble.CornerRadius = new CornerRadius(14);
            bubble.Background = Theme.Brush("#FF05060C");
            bubble.BorderBrush = Fx.Neon(0.9);
            bubble.BorderThickness = new Thickness(1.3);
                        StackPanel info = Row();
            info.Margin = new Thickness(7, 0, 0, 0);
            bubbleIcon = Theme.Glyph(0xE767, 13, white);
            bubbleIcon.Width = 14;
            bubbleText = Theme.Label("", 12, white);
            bubbleText.Margin = new Thickness(8, 0, 0, 0);
            info.Children.Add(bubbleIcon);
            info.Children.Add(bubbleText);
            bubble.Child = info;
            bubble.ClipToBounds = true;
            drops.IsHitTestVisible = false;
            drops.Children.Add(neck);
            drops.Children.Add(bubble);
            bubble.Visibility = neck.Visibility = Visibility.Hidden;

            layers.Children.Add(drops);
            layers.Children.Add(glow);
            layers.Children.Add(shape);
            fx = new NotchFx(shape, WindowW);
            fx.TwinClick = delegate
            {
                if (Extras.TimerEnd != null) Extras.TimerEnd = null;
                else Audio.MicMuted = false;
                UpdateTwin();
            };
            stage.RenderTransform = lift;
            stage.Children.Add(layers);
            stage.Children.Add(fx);
            Content = stage;

            AllowDrop = true;
            DragEnter += delegate(object o, DragEventArgs e) { SafeEffect(e); Expand(true); };
            DragOver += delegate(object o, DragEventArgs e) { SafeEffect(e); };
            Drop += OnDrop;
            shape.MouseEnter += delegate { closeDelay.Stop(); Expand(true); };
            shape.MouseLeave += delegate { closeDelay.Start(); };

            closeDelay.Interval = TimeSpan.FromMilliseconds(350);
            closeDelay.Tick += delegate
            {
                closeDelay.Stop();
                if (SelfTest.Active) return;
                if (!Inside() && !dragging && !menuOpen && Mouse.LeftButton != MouseButtonState.Pressed) Expand(false);
                else closeDelay.Start();
            };
            tick.Interval = TimeSpan.FromMilliseconds(250);
            tick.Tick += delegate { try { Update(); } catch (Exception ex) { Log.Write(ex); } };
            Loaded += delegate
            {
                RefreshShelf(); Update(); tick.Start(); Radios.Refresh(); Fx.Appear(layers, -40, 600, 0);
                FullScreen.Changed += OnFullScreen;
                Notifications.Arrived += OnNote;
                if (FullScreen.Active || FullScreen.Maximized) OnFullScreen(true);
            };
            Closing += delegate
            {
                tick.Stop(); closeDelay.Stop(); CompositionTarget.Rendering -= DropFrame;
                FullScreen.Changed -= OnFullScreen;
                Notifications.Arrived -= OnNote;
                fx.Reset();
            };
        }

        StackPanel Row() { StackPanel p = new StackPanel(); p.Orientation = Orientation.Horizontal; return p; }

        Border Round(int glyph, string tip, Action click)
        {
            Border b = Theme.Button(Theme.Glyph(glyph, 16, Brushes.White), Theme.Brush("#1C1F27"), Theme.Brush(S.Accent), click);
            b.Width = 44; b.Height = 36; b.Padding = new Thickness(0);
            b.Margin = new Thickness(4, 0, 4, 0);
            b.ToolTip = tip;
            return b;
        }

        FrameworkElement Meter(TextBlock label, Rectangle bar)
        {
            StackPanel p = Row();
            p.Margin = new Thickness(0, 0, 22, 0);
            label.Width = 62;
            p.Children.Add(label);
            Grid g = new Grid();
            g.Width = 110; g.Height = 6;
            Rectangle back = new Rectangle();
            back.Fill = Theme.Brush("#272B35"); back.RadiusX = back.RadiusY = 3;
            bar.Fill = Theme.Accent; bar.RadiusX = bar.RadiusY = 3;
            bar.HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(back); g.Children.Add(bar);
            p.Children.Add(g);
            return p;
        }

        bool Inside()
        {
            Point p = Cursor_();
            return Math.Abs(p.X - SystemParameters.PrimaryScreenWidth / 2) <= shape.ActualWidth / 2 && p.Y <= shape.ActualHeight;
        }

        public void Expand(bool value)
        {
            if (open == value) return;
            open = value;
            if (value) fx.Reset();
            double height = ClosedHeight;
            if (value)
            {
                if ((DateTime.Now - radiosRead).TotalSeconds > 6) { radiosRead = DateTime.Now; Radios.Refresh(); }
                Brightness.Read();
                showUntil = DateTime.MinValue;
                UpdateVolume(); UpdateTiles();
                big.Visibility = Visibility.Visible;
                big.Measure(new Size(OpenWidth, double.PositiveInfinity));
                height = big.DesiredSize.Height + 14;
                small.Visibility = Visibility.Collapsed;
                backdrop.Source = Glassy.Capture(new Rect((SystemParameters.PrimaryScreenWidth - OpenWidth) / 2, 0, OpenWidth, height));
                backdrop.Width = OpenWidth + 48; backdrop.Height = height + 48;
                backdrop.VerticalAlignment = VerticalAlignment.Top;
                backdrop.HorizontalAlignment = HorizontalAlignment.Center;
                glassLayers.Visibility = Visibility.Visible;
                Fx.Appear(glassLayers, 0, 480, 0);
                Fx.Appear(big, -14, 420, 70);
                Update();
            }
            else
            {
                big.Visibility = Visibility.Collapsed;
                glassLayers.Visibility = Visibility.Collapsed;
                small.Visibility = Visibility.Visible;
                Fx.Appear(small, -6, 300, 120);
            }
            shape.CornerRadius = new CornerRadius(0, 0, value ? 28 : 18, value ? 28 : 18);
            Animate(FrameworkElement.WidthProperty, value ? OpenWidth : S.NotchWidth);
            Animate(FrameworkElement.HeightProperty, height);
        }

        void Animate(DependencyProperty p, double to)
        {
            DoubleAnimation a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(720));
            a.EasingFunction = Fx.Ease(EasingMode.EaseOut);
            shape.BeginAnimation(p, a);
        }

        class Tile
        {
            public Border View;
            public TextBlock Icon, State;
        }

        Tile AddTile(Panel parent, int glyph, string title, string tip, Action click)
        {
            Tile t = new Tile();
            StackPanel row = Row();
            row.VerticalAlignment = VerticalAlignment.Center;
            t.Icon = Theme.Glyph(glyph, 17, Brushes.White);
            t.Icon.Width = 26;
            row.Children.Add(t.Icon);
            StackPanel text = new StackPanel();
            text.Margin = new Thickness(6, 0, 0, 0);
            TextBlock name = Theme.Label(title, 12, Brushes.White);
            name.FontWeight = FontWeights.SemiBold;
            text.Children.Add(name);
            t.State = Theme.Label("", 10.5, Theme.Brush("#C9CCDA"));
            t.State.MaxWidth = 90;
            t.State.TextTrimming = TextTrimming.CharacterEllipsis;
            text.Children.Add(t.State);
            row.Children.Add(text);
            t.View = new Border();
            t.View.Child = row;
            t.View.Height = 52;
            t.View.Margin = new Thickness(4);
            t.View.Padding = new Thickness(10, 0, 6, 0);
            t.View.CornerRadius = new CornerRadius(16);
            t.View.BorderThickness = new Thickness(1);
            t.View.Cursor = System.Windows.Input.Cursors.Hand;
            t.View.ToolTip = tip;
            ScaleTransform s = new ScaleTransform(1, 1);
            t.View.RenderTransform = s;
            t.View.RenderTransformOrigin = new Point(0.5, 0.5);
            Action<double> scale = delegate(double v)
            {
                s.BeginAnimation(ScaleTransform.ScaleXProperty, Fx.To(v, 220));
                s.BeginAnimation(ScaleTransform.ScaleYProperty, Fx.To(v, 220));
            };
            t.View.MouseEnter += delegate { scale(1.04); };
            t.View.MouseLeave += delegate { scale(1); };
            t.View.MouseLeftButtonDown += delegate { scale(0.94); };
            t.View.MouseLeftButtonUp += delegate
            {
                scale(1.04);
                try { click(); } catch (Exception ex) { Log.Write(ex); }
            };
            Paint(t, false);
            parent.Children.Add(t.View);
            return t;
        }

        void Paint(Tile t, bool on)
        {
            t.View.Background = on ? Fx.Neon(0.55) : (Brush)Theme.Brush("#22FFFFFF");
            t.View.BorderBrush = on ? Fx.Neon(1) : (Brush)Theme.Brush("#1FFFFFFF");
        }

        void Set(Tile t, bool on, string state)
        {
            Paint(t, on);
            t.State.Text = state;
        }

        void UpdateTiles()
        {
            string w = Radios.Wifi, b = Radios.Bluetooth;
            string waiting = Radios.Busy ? "Bekle..." : "Bulunamadı";
            Set(wifi, w == "On", w == null || Radios.Busy ? waiting : (w == "On" ? (Radios.Ssid ?? "Açık") : "Kapalı"));
            Set(bluetooth, b == "On", b == null || Radios.Busy ? waiting : (b == "On" ? "Açık" : "Kapalı"));
            bool muted = Audio.Muted, micOff = Audio.MicMuted, night = Extras.WindowsDark;
            Set(sound, !muted, muted ? "Sessiz" : "Açık");
            sound.Icon.Text = ((char)(muted ? 0xE74F : 0xE767)).ToString();
            Set(mic, !micOff, micOff ? "Susturuldu" : "Açık");
            Set(dark, night, night ? "Açık" : "Kapalı");
            Set(awake, Extras.KeepAwake, Extras.KeepAwake ? "Açık" : "Kapalı");
            Set(timer, Extras.TimerEnd != null, Extras.TimerEnd == null ? "Kapalı" : Remaining());
        }

        static string Remaining()
        {
            TimeSpan left = Extras.TimerEnd.Value - DateTime.Now;
            if (left < TimeSpan.Zero) left = TimeSpan.Zero;
            return ((int)left.TotalMinutes).ToString("00") + ":" + left.Seconds.ToString("00");
        }

        void TimerMenu()
        {
            ContextMenu m = new ContextMenu();
            foreach (int minutes in new int[] { 1, 5, 15, 25, 50 })
            {
                int value = minutes;
                m.Items.Add(Theme.Item(value + " dakika", delegate { Extras.TimerEnd = DateTime.Now.AddMinutes(value); UpdateTiles(); }));
            }
            if (Extras.TimerEnd != null) m.Items.Add(Theme.Item("Durdur", delegate { Extras.TimerEnd = null; UpdateTiles(); }));
            menuOpen = true;
            m.Closed += delegate { menuOpen = false; };
            Native.SetForegroundWindow(Handle);
            m.IsOpen = true;
        }

        // ---------- tam ekran ----------
        void OnFullScreen(bool full)
        {
            peeking = false; peekSince = DateTime.MinValue;
            if (full)
            {
                Expand(false);
                showUntil = DateTime.MinValue;
                fx.Reset();
                Slide(true);
            }
            else
            {
                Slide(false);
                if (timeUp)
                {
                    timeUp = false;
                    Bubble(0xE916, "Süre doldu!", 8);
                }
                else if (missed > 0)
                {
                    fx.Swarm(Math.Min(40, 14 + missed * 4));
                    Bubble(0xEA8F, missed + " yeni bildirim", 4);
                    missed = 0;
                }
            }
        }

        // Yukari kayip kaybolur / geri iner.
        void Slide(bool hide)
        {
            if (hidden == hide) return;
            hidden = hide;
            if (!hide) Visibility = Visibility.Visible;
            DoubleAnimation y = Fx.To(hide ? -(shape.ActualHeight + 16) : 0, 260);
            DoubleAnimation o = Fx.To(hide ? 0 : 1, 260);
            o.Completed += delegate { if (hidden) Visibility = Visibility.Hidden; };
            lift.BeginAnimation(TranslateTransform.YProperty, y);
            stage.BeginAnimation(UIElement.OpacityProperty, o);
        }

        // Istege bagli: tam ekranda imleci ust kenarda bekletince notch iner.
        void Peek()
        {
            // Buyutulmus pencerede her zaman; tam ekranda yalnizca ayar aciksa.
            if (FullScreen.Active && !S.PeekInFullScreen) return;
            Point p = Cursor_();
            double half = S.NotchWidth / 2.0;
            double dx = Math.Abs(p.X - SystemParameters.PrimaryScreenWidth / 2);
            if (!peeking)
            {
                if (p.Y > 2 || dx > half) { peekSince = DateTime.MinValue; return; }
                if (peekSince == DateTime.MinValue) peekSince = DateTime.Now;
                if ((DateTime.Now - peekSince).TotalMilliseconds >= 600) { peeking = true; Slide(false); KeepOnTop(); }
            }
            else if (!open && !Inside()) { peeking = false; peekSince = DateTime.MinValue; Slide(true); }
        }

        void OnNote(Note n)
        {
            if (S.DoNotDisturb) return;
            if (FullScreen.Active) missed++;
            else if (!open && !hidden) fx.Swarm(18);
        }

        // Zamanlayici ya da kapali mikrofon varken ikiz kure ayrilir.
        void UpdateTwin()
        {
            if (open || hidden) return;
            if (Extras.TimerEnd != null)
            {
                DateTime end = Extras.TimerEnd.Value;
                if (end != timerSeen) { timerSeen = end; timerTotal = Math.Max(1, (end - DateTime.Now).TotalSeconds); }
                double left = Math.Max(0, (end - DateTime.Now).TotalSeconds);
                string text = left >= 60 ? (int)Math.Ceiling(left / 60) + "dk" : ((int)Math.Ceiling(left)).ToString();
                fx.Twin(text, left / timerTotal, Fx.Neon(1), false);
            }
            else if (Audio.MicMuted) fx.Twin(((char)0xE720).ToString(), 1, Theme.Brush("#FF4F6D"), true);
            else fx.Twin(null, 0, null, false);
        }

        public void PreviewSwarm() { fx.Swarm(26); }
        public void PreviewDrip() { fx.Drip(); }
        public void PreviewTwin()
        {
            if (Extras.TimerEnd == null) Extras.TimerEnd = DateTime.Now.AddSeconds(20);
            UpdateTwin();
        }

        // ---------- kopan damla ----------
        public void PreviewDroplet() { Bubble(0xE95A, "Merhaba, ben Burxk", 3.5); }

        void Bubble(int glyph, string text, double seconds)
        {
            bubbleIcon.Text = ((char)glyph).ToString();
            bubbleText.Text = text;
            showUntil = DateTime.Now.AddSeconds(seconds);
            WakeDrop();
        }

        void WakeDrop()
        {
            bubbleText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            textWidth = bubbleText.Text.Length == 0 ? 0 : bubbleText.DesiredSize.Width + 8;
            if (dropping) return;
            dropping = true;
            lastFrame = TimeSpan.Zero;
            CompositionTarget.Rendering += DropFrame;
        }

        // Yayli hareket: damla uzar, incelir, kopar; donerken tekrar birlesir.
        void DropFrame(object o, EventArgs e)
        {
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            if (now == lastFrame) return;
            double dt = lastFrame == TimeSpan.Zero ? 1.0 / 60 : Math.Min(0.033, (now - lastFrame).TotalSeconds);
            lastFrame = now;
            double target = !open && DateTime.Now < showUntil ? 1 : 0;
            speed += ((target - drop) * 70 - speed * 11.5) * dt;
            drop += speed * dt;
            if (target == 0 && (open || (drop < 0.01 && Math.Abs(speed) < 0.05)))
            {
                drop = 0; speed = 0; dropping = false;
                bubble.Visibility = neck.Visibility = Visibility.Hidden;
                CompositionTarget.Rendering -= DropFrame;
                return;
            }
            double p = Math.Max(0, drop);
            double grow = Math.Max(0, Math.Min(1, (p - 0.45) / 0.55));
            double width = 28 + (textWidth > 0 ? (textWidth + 2) * grow : 0);
            double edge = WindowW / 2 + shape.ActualWidth / 2;
            double left = edge - 34 + p * 52;
            bubble.Width = width;
            Canvas.SetLeft(bubble, left);
            Canvas.SetTop(bubble, 3);
            bubble.Visibility = Visibility.Visible;
            double gap = left - edge;
            if (gap < 15)
            {
                double half = 13 * Math.Max(0.08, Math.Min(1, 1 - gap / 15));
                double a = edge - 10, b = left + 14, mid = (edge + left) / 2;
                StreamGeometry g = new StreamGeometry();
                using (StreamGeometryContext c = g.Open())
                {
                    c.BeginFigure(new Point(a, 3), true, true);
                    c.QuadraticBezierTo(new Point(mid, 17 - half * 0.9), new Point(b, 4), false, true);
                    c.LineTo(new Point(b, 30), false, true);
                    c.QuadraticBezierTo(new Point(mid, 17 + half * 0.9), new Point(a, 31), false, true);
                }
                neck.Data = g;
                neck.Visibility = Visibility.Visible;
            }
            else neck.Visibility = Visibility.Hidden;
        }

        // Olaylari izleyip damlayi tetikler.
        void Watch(WF.PowerStatus power)
        {
            float volumeNow = Audio.Volume;
            bool muteNow = Audio.Muted;
            bool changed = lastVolume >= 0 && (Math.Abs(volumeNow - lastVolume) > 0.005f || muteNow != lastMute);
            lastVolume = volumeNow; lastMute = muteNow;
            bool plug = power.PowerLineStatus != lastPower;
            lastPower = power.PowerLineStatus;

            if (Extras.TimerEnd != null && DateTime.Now >= Extras.TimerEnd.Value)
            {
                Extras.TimerEnd = null;
                System.Media.SystemSounds.Exclamation.Play();
                Bubble(0xE916, "Süre doldu!", 10);
                timeUp = hidden;
                return;
            }
            if (hidden || open) return;
            if (plug) fx.Drip();
            else if (S.IdleDrip && DateTime.Now >= nextDrip)
            {
                nextDrip = DateTime.Now.AddSeconds(35);
                fx.Drip();
            }
            if (!S.Droplet) return;
            if (changed) Bubble(muteNow ? 0xE74F : 0xE767, muteNow ? "Sessiz" : "Ses %" + (int)Math.Round(volumeNow * 100), 2);
            else if (plug) Bubble(0xEBB5, power.PowerLineStatus == WF.PowerLineStatus.Online ? "Şarj oluyor" : "Şarjdan çıktı", 3);
            else if (!S.FxTwin && Extras.TimerEnd != null && (DateTime.Now >= showUntil || bubbleIcon.Text == ((char)0xE916).ToString()))
                Bubble(0xE916, Remaining(), 1.2);
        }

        void UpdateVolume()
        {
            updating = true;
            volume.Value = Audio.Volume * 100;
            muteGlyph.Text = ((char)(Audio.Muted ? 0xE74F : 0xE767)).ToString();
            int level = Brightness.Value;
            if (level >= 0)
            {
                light.Value = level;
                if (lightRow.Visibility != Visibility.Visible)
                {
                    lightRow.Visibility = Visibility.Visible;
                    if (open)
                    {
                        big.Measure(new Size(OpenWidth, double.PositiveInfinity));
                        Animate(FrameworkElement.HeightProperty, big.DesiredSize.Height + 14);
                    }
                }
            }
            updating = false;
        }

        void Update()
        {
            if (hidden)
            {
                // Gizliyken de zamanlayici calismaya devam eder.
                Watch(WF.SystemInformation.PowerStatus);
                Peek();
                return;
            }
            if (peeking) Peek();
            if (!menuOpen) KeepOnTop();
            if (open && !closeDelay.IsEnabled && !Inside()) closeDelay.Start();

            // Otomatik gizleme: ust kenara dokununca gorunur.
            if (S.NotchAutoHide && !open)
            {
                Point p = Cursor_();
                bool near = p.Y < ClosedHeight && Math.Abs(p.X - SystemParameters.PrimaryScreenWidth / 2) < S.NotchWidth / 2.0;
                shape.Opacity = near ? 1 : 0.01;
            }
            else shape.Opacity = 1;
            glow.Opacity = shape.Opacity < 1 ? 0 : 1;

            DateTime now = DateTime.Now;
            string time = now.ToString(S.NotchSeconds ? "HH:mm:ss" : "HH:mm");
            badge.Text = Notifications.Unread > 0 ? "● " + Notifications.Unread : "";
            smallTime.Text = time;
            bigTime.Text = time;
            bigDate.Text = now.ToString("d MMMM yyyy, dddd", new System.Globalization.CultureInfo("tr-TR"));

            WF.PowerStatus power = WF.SystemInformation.PowerStatus;
            string battery = "";
            if ((power.BatteryChargeStatus & WF.BatteryChargeStatus.NoSystemBattery) == 0 && power.BatteryLifePercent <= 1)
                battery = "%" + (int)(power.BatteryLifePercent * 100) + (power.PowerLineStatus == WF.PowerLineStatus.Online ? " ⚡" : "");
            smallBattery.Text = battery;
            batteryText.Text = battery.Length > 0 ? "Pil " + battery : "";

            if (++counter % 4 == 0) SystemLoad();
            Watch(power);
            UpdateTwin();
            if (open)
            {
                if (Mouse.LeftButton != MouseButtonState.Pressed) UpdateVolume();
                if (counter % 4 == 0 || (radiosBusy && !Radios.Busy)) { radiosBusy = Radios.Busy; UpdateTiles(); }
            }
        }

        void SystemLoad()
        {
            long idle, kernel, user;
            if (Native.GetSystemTimes(out idle, out kernel, out user))
            {
                long total = kernel + user;
                if (lastTotal != 0 && total > lastTotal)
                {
                    double cpu = Math.Max(0, Math.Min(1, 1 - (double)(idle - lastIdle) / (total - lastTotal)));
                    cpuText.Text = "CPU %" + (int)(cpu * 100);
                    cpuBar.Width = 110 * cpu;
                }
                lastIdle = idle; lastTotal = total;
            }
            MEMORYSTATUSEX m = new MEMORYSTATUSEX();
            if (Native.GlobalMemoryStatusEx(m))
            {
                ramText.Text = "RAM %" + m.dwMemoryLoad;
                ramBar.Width = 110 * m.dwMemoryLoad / 100.0;
            }
        }

        void OnDrop(object o, DragEventArgs e)
        {
            SafeEffect(e);
            if (dragging || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            foreach (string f in (string[])e.Data.GetData(DataFormats.FileDrop))
                if (!S.Shelf.Contains(f)) S.Shelf.Add(f);
            S.Save();
            RefreshShelf();
        }

        void RefreshShelf()
        {
            shelf.Children.Clear();
            S.Shelf.RemoveAll(delegate(string f) { return !File.Exists(f) && !Directory.Exists(f); });
            if (S.Shelf.Count == 0)
            {
                TextBlock hint = Theme.Label("Dosya rafı: geçici olarak tutmak istediğin dosyaları buraya sürükle", 12, Theme.Brush("#6F7586"));
                hint.Margin = new Thickness(16, 17, 0, 0);
                shelf.Children.Add(hint);
                return;
            }
            foreach (string f in S.Shelf)
            {
                string path = f;
                Image img = new Image();
                img.Source = Native.Icon(path);
                img.Width = img.Height = 34;
                Border b = new Border();
                b.Child = img; b.Padding = new Thickness(7, 9, 7, 9);
                b.Background = Brushes.Transparent;
                b.ToolTip = System.IO.Path.GetFileName(path);
                b.Cursor = System.Windows.Input.Cursors.Hand;
                Point start = new Point();
                bool down = false;
                b.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { down = true; start = e.GetPosition(b); };
                b.MouseMove += delegate(object o, MouseEventArgs e)
                {
                    if (!down || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(b) - start).Length < 6) return;
                    down = false;
                    dragging = true;
                    DataObject data = new DataObject(DataFormats.FileDrop, new string[] { path });
                    // Yalnizca kopyalama/baglanti: asil dosya yanlislikla tasinmasin.
                    DragDrop.DoDragDrop(b, data, DragDropEffects.Copy | DragDropEffects.Link);
                    dragging = false;
                };
                b.MouseLeftButtonUp += delegate { if (down) { down = false; Shell.Open(path); } };
                b.MouseRightButtonUp += delegate
                {
                    ContextMenu m = new ContextMenu();
                    m.Items.Add(Theme.Item("Raftan kaldır", delegate { S.Shelf.Remove(path); S.Save(); RefreshShelf(); }));
                    m.Items.Add(Theme.Item("Rafı temizle", delegate { S.Shelf.Clear(); S.Save(); RefreshShelf(); }));
                    menuOpen = true;
                    m.Closed += delegate { menuOpen = false; };
                    Native.SetForegroundWindow(Handle);
                    m.IsOpen = true;
                };
                shelf.Children.Add(b);
            }
        }
    }
}
