using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;

namespace NotchDock
{
    public class SettingsWindow : Window
    {
        readonly StackPanel page = new StackPanel();
        readonly ScrollViewer scroll = new ScrollViewer();
        readonly DispatcherTimer apply = new DispatcherTimer();
        int current;
        StackPanel card;

        Settings S { get { return App.Settings; } }

        public const int PageCount = 8;
        bool lockToo = true;

        public void GoTo(int index) { current = index; Build(); }

        public SettingsWindow()
        {
            Title = "Burxk Customizing";
            Width = 860;
            Height = Math.Min(660, SystemParameters.WorkArea.Height - 40);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            // Kaydirici surerken her adimda yeniden cizmemek icin kisa gecikme.
            apply.Interval = TimeSpan.FromMilliseconds(300);
            apply.Tick += delegate { apply.Stop(); App.Current_.Apply(); };
            Closed += delegate { if (apply.IsEnabled) { apply.Stop(); App.Current_.Apply(); } };
            Build();
        }

        void Build()
        {
            Theme.Resources();
            Background = Fx.Glass(Theme.Parse(S.LightTheme ? "#F1F2F8" : "#0E1019"), 1);
            Grid g = new Grid();
            ColumnDefinition left = new ColumnDefinition();
            left.Width = new GridLength(200);
            g.ColumnDefinitions.Add(left);
            g.ColumnDefinitions.Add(new ColumnDefinition());

            StackPanel nav = new StackPanel();
            nav.Margin = new Thickness(14, 18, 14, 14);
            StackPanel head = new StackPanel();
            head.Orientation = Orientation.Horizontal;
            head.Margin = new Thickness(8, 0, 0, 18);
            head.Children.Add(Fx.Logo(34));
            StackPanel names_ = new StackPanel();
            names_.Margin = new Thickness(10, 0, 0, 0);
            TextBlock brand = Theme.Label("Burxk", 20, Theme.Text);
            brand.FontWeight = FontWeights.Bold;
            names_.Children.Add(brand);
            names_.Children.Add(Theme.Label("Customizing", 11.5, Theme.Dim));
            head.Children.Add(names_);
            nav.Children.Add(head);
            string[] names = { "Genel", "Dock", "Uygulamalar", "Notch", "Duvar kağıdı", "Temalar", "Giriş ekranı", "Bildirimler" };
            int[] icons = { 0xE713, 0xE90E, 0xE71D, 0xE70D, 0xE91B, 0xE790, 0xE72E, 0xEA8F };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                bool on = i == current;
                StackPanel row = new StackPanel();
                row.Orientation = Orientation.Horizontal;
                TextBlock ic = Theme.Glyph(icons[i], 15, on ? Brushes.White : Theme.Dim);
                ic.Width = 28;
                row.Children.Add(ic);
                row.Children.Add(Theme.Label(names[i], 13.5, on ? Brushes.White : Theme.Text));
                Border b = Theme.Button(row, on ? Fx.Neon(0.85) : Brushes.Transparent, on ? Fx.Neon(0.85) : Theme.Soft,
                    delegate { current = index; Build(); });
                b.Margin = new Thickness(0, 2, 0, 2);
                nav.Children.Add(b);
            }
            g.Children.Add(nav);

            page.Children.Clear();
            page.Margin = new Thickness(10, 18, 24, 24);
            if (scroll.Parent != null) ((Panel)scroll.Parent).Children.Remove(scroll);
            scroll.Content = page;
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            Grid.SetColumn(scroll, 1);
            g.Children.Add(scroll);
            Content = g;
            scroll.ScrollToTop();

            TextBlock title = Theme.Label(names[current], 24, Theme.Text);
            title.FontWeight = FontWeights.SemiBold;
            title.Margin = new Thickness(4, 0, 0, 12);
            page.Children.Add(title);

            if (current == 0) General();
            else if (current == 1) DockPage();
            else if (current == 2) AppsPage();
            else if (current == 3) NotchPage();
            else if (current == 4) WallpaperPage();
            else if (current == 5) ThemesPage();
            else if (current == 6) LockPage();
            else NotifyPage();
        }

        void Later() { S.Save(); apply.Stop(); apply.Start(); }

        // ---------- yapi taslari ----------
        void Card(string title)
        {
            card = new StackPanel();
            Border b = new Border();
            b.Background = Theme.Card;
            b.CornerRadius = new CornerRadius(14);
            b.Padding = new Thickness(18, 12, 18, 12);
            b.Margin = new Thickness(0, 0, 0, 12);
            b.Child = card;
            b.BorderBrush = Fx.Neon(0.22);
            b.BorderThickness = new Thickness(1);
            Fx.Appear(b, 18, 360, Math.Min(page.Children.Count, 6) * 45);
            if (title != null)
            {
                TextBlock t = Theme.Label(title, 12, Theme.Dim);
                t.Margin = new Thickness(0, 0, 0, 6);
                card.Children.Add(t);
            }
            page.Children.Add(b);
        }

        void Row(string label, FrameworkElement control)
        {
            DockPanel d = new DockPanel();
            d.MinHeight = 38;
            DockPanel.SetDock(control, Dock.Right);
            control.VerticalAlignment = VerticalAlignment.Center;
            d.Children.Add(control);
            TextBlock t = Theme.Label(label, 13.5, Theme.Text);
            t.TextWrapping = TextWrapping.Wrap;
            t.Margin = new Thickness(0, 0, 12, 0);
            d.Children.Add(t);
            card.Children.Add(d);
        }

        void Toggle(string label, bool value, Action<bool> set)
        {
            Border track = new Border();
            track.Width = 42; track.Height = 23; track.CornerRadius = new CornerRadius(12);
            track.Cursor = System.Windows.Input.Cursors.Hand;
            Ellipse knob = new Ellipse();
            knob.Width = knob.Height = 17; knob.Fill = Brushes.White;
            knob.HorizontalAlignment = HorizontalAlignment.Left;
            track.Child = knob;
            bool state = value;
            knob.Margin = new Thickness(state ? 22 : 3, 0, 0, 0);
            track.Background = state ? (Brush)Fx.Neon(1) : Theme.Soft;
            track.MouseLeftButtonUp += delegate
            {
                state = !state;
                track.Background = state ? (Brush)Fx.Neon(1) : Theme.Soft;
                ThicknessAnimation slide = new ThicknessAnimation(new Thickness(state ? 22 : 3, 0, 0, 0), TimeSpan.FromMilliseconds(240));
                slide.EasingFunction = Fx.Ease(System.Windows.Media.Animation.EasingMode.EaseOut);
                knob.BeginAnimation(FrameworkElement.MarginProperty, slide);
                set(state); Later();
            };
            Row(label, track);
        }

        void Range(string label, double min, double max, double step, double value, string format, Action<double> set)
        {
            StackPanel p = new StackPanel();
            p.Orientation = Orientation.Horizontal;
            Slider s = new Slider();
            s.Minimum = min; s.Maximum = max; s.Width = 220;
            s.TickFrequency = step; s.IsSnapToTickEnabled = true;
            s.Value = value;
            TextBlock v = Theme.Label(value.ToString(format), 12.5, Theme.Dim);
            v.Width = 50; v.TextAlignment = TextAlignment.Right;
            s.ValueChanged += delegate { v.Text = s.Value.ToString(format); set(s.Value); Later(); };
            p.Children.Add(s); p.Children.Add(v);
            Row(label, p);
        }

        Border Btn(string text, Action click)
        {
            Border b = Theme.Button(Theme.Label(text, 13, Theme.Text), Theme.Soft, Theme.Brush("#806C8CFF"), click);
            b.Margin = new Thickness(0, 4, 8, 4);
            b.HorizontalAlignment = HorizontalAlignment.Left;
            return b;
        }

        WrapPanel Wrap() { WrapPanel w = new WrapPanel(); card.Children.Add(w); return w; }

        Border Swatch(Brush fill, double w, double h, bool selected, Action click)
        {
            Border b = new Border();
            b.Width = w; b.Height = h; b.Background = fill;
            b.CornerRadius = new CornerRadius(Math.Min(16, h / 3));
            b.Margin = new Thickness(0, 4, 10, 4);
            b.BorderThickness = new Thickness(selected ? 3 : 0);
            b.BorderBrush = Theme.Text;
            b.Cursor = System.Windows.Input.Cursors.Hand;
            b.MouseLeftButtonUp += delegate { try { click(); } catch (Exception ex) { Log.Write(ex); } };
            return b;
        }

        // ---------- sayfalar ----------
        void General()
        {
            Card("Görünüm");
            Toggle("Açık tema", S.LightTheme, delegate(bool v) { S.LightTheme = v; Dispatcher.BeginInvoke(new Action(Build)); });
            card.Children.Add(Theme.Label("Vurgu rengi", 13.5, Theme.Text));
            WrapPanel w = Wrap();
            string[] colors = { "#6C8CFF", "#A66CFF", "#FF5C8A", "#FF7A45", "#F5B82E", "#2FBF71", "#17B8C4", "#7C8494" };
            foreach (string c in colors)
            {
                string color = c;
                w.Children.Add(Swatch(Theme.Brush(color), 30, 30, S.Accent == color, delegate { S.Accent = color; Later(); Build(); }));
            }

            Card("Cam, neon ve sıvı");
            Range("Neon parlaklığı", 0, 1, 0.05, S.Neon, "0.00", delegate(double v) { S.Neon = v; });
            Toggle("Sıvı ışık animasyonu", S.Liquid, delegate(bool v) { S.Liquid = v; });

            Card("Başlat menüsü");
            Toggle("Windows tuşu Burxk Başlat menüsünü açsın", S.WinKeyMenu, delegate(bool v) { S.WinKeyMenu = v; });

            Card("Windows");
            Toggle("Windows ile birlikte başlat", App.Autostart, delegate(bool v) { App.Autostart = v; });
            Toggle("Windows görev çubuğunu gizle", S.HideTaskbar, delegate(bool v) { S.HideTaskbar = v; });
            TextBlock note = Theme.Label("Çıkışta görev çubuğu eski haline döner. Sistem tepsisine Win + B ile ulaşabilirsin.", 12, Theme.Dim);
            note.TextWrapping = TextWrapping.Wrap;
            card.Children.Add(note);

            Card(null);
            WrapPanel a = Wrap();
            a.Children.Add(Btn("Burxk Customizing'den çık", delegate { App.Current_.Quit(); }));
        }

        void DockPage()
        {
            Card(null);
            Toggle("Dock açık", S.DockEnabled, delegate(bool v) { S.DockEnabled = v; });
            Toggle("Otomatik gizle", S.DockAutoHide, delegate(bool v) { S.DockAutoHide = v; });
            Toggle("Büyütülmüş pencereler dock'un altına girmesin", S.ReserveSpace, delegate(bool v) { S.ReserveSpace = v; });
            Card("Boyut ve stil");
            Range("İkon boyutu", 32, 72, 2, S.IconSize, "0", delegate(double v) { S.IconSize = (int)v; });
            Range("Üzerine gelince büyütme", 1, 2.2, 0.1, S.Magnification, "0.0", delegate(double v) { S.Magnification = v; });
            Range("Arka plan opaklığı", 0.1, 1, 0.05, S.DockOpacity, "0.00", delegate(double v) { S.DockOpacity = v; });
            Range("Köşe yuvarlaklığı", 0, 36, 1, S.DockRadius, "0", delegate(double v) { S.DockRadius = (int)v; });
            Range("Alt boşluk", 0, 30, 1, S.DockMargin, "0", delegate(double v) { S.DockMargin = (int)v; });
            Card("İçerik");
            Toggle("Açık uygulamaları göster", S.ShowRunning, delegate(bool v) { S.ShowRunning = v; });
            Toggle("Başlat düğmesi", S.ShowStart, delegate(bool v) { S.ShowStart = v; });
            Toggle("Geri Dönüşüm Kutusu", S.ShowTrash, delegate(bool v) { S.ShowTrash = v; });
        }

        void AppsPage()
        {
            Card("Dosya veya klasör ekle (dock'un üzerine sürükleyip bırakabilirsin de)");
            WrapPanel w = Wrap();
            w.Children.Add(Btn("Dosya / program seç", delegate
            {
                OpenFileDialog d = new OpenFileDialog();
                d.DereferenceLinks = false;
                if (d.ShowDialog(this) == true) Pin(d.FileName);
            }));
            w.Children.Add(Btn("Klasör seç", delegate
            {
                WF.FolderBrowserDialog d = new WF.FolderBrowserDialog();
                if (d.ShowDialog() == WF.DialogResult.OK) Pin(d.SelectedPath);
            }));

            Card("Yüklü uygulamalar: ara ve tıklayarak sabitle / kaldır");
            TextBox search = new TextBox();
            search.FontSize = 14; search.Padding = new Thickness(8, 6, 8, 6);
            search.Background = Theme.Soft; search.Foreground = Theme.Text; search.CaretBrush = Theme.Text;
            search.BorderThickness = new Thickness(0);
            card.Children.Add(search);
            StackPanel list = new StackPanel();
            card.Children.Add(list);
            Action fill = null;
            fill = delegate
            {
                list.Children.Clear();
                System.Globalization.CompareInfo compare = System.Globalization.CultureInfo.CurrentCulture.CompareInfo;
                int n = 0;
                foreach (KeyValuePair<string, string> a in Shell.Apps())
                {
                    if (search.Text.Length > 0 && compare.IndexOf(a.Key, search.Text, System.Globalization.CompareOptions.IgnoreCase) < 0) continue;
                    if (++n > 40) break;
                    string path = a.Value;
                    bool pinned = S.Pinned.Contains(path);
                    DockPanel row = new DockPanel();
                    Image img = new Image();
                    img.Source = Native.Icon(path);
                    img.Width = img.Height = 22; img.Margin = new Thickness(0, 0, 10, 0);
                    row.Children.Add(img);
                    TextBlock state = Theme.Glyph(pinned ? 0xE73E : 0xE710, 13, pinned ? Theme.Accent : Theme.Dim);
                    DockPanel.SetDock(state, Dock.Right);
                    row.Children.Add(state);
                    row.Children.Add(Theme.Label(a.Key, 13, Theme.Text));
                    Border b = Theme.Button(row, Brushes.Transparent, Theme.Soft, delegate
                    {
                        if (S.Pinned.Contains(path)) S.Pinned.Remove(path); else S.Pinned.Add(path);
                        Later();
                        fill();
                    });
                    list.Children.Add(b);
                }
            };
            search.TextChanged += delegate { fill(); };
            fill();
        }

        void Pin(string path)
        {
            if (!S.Pinned.Contains(path)) S.Pinned.Add(path);
            Later();
        }

        void NotchPage()
        {
            Card(null);
            Toggle("Notch açık", S.NotchEnabled, delegate(bool v) { S.NotchEnabled = v; });
            Toggle("Kapalıyken gizle (üst orta kenara gelince görünsün)", S.NotchAutoHide, delegate(bool v) { S.NotchAutoHide = v; });
            Toggle("Saniyeyi göster", S.NotchSeconds, delegate(bool v) { S.NotchSeconds = v; });
            Range("Kapalı genişlik", 140, 340, 10, S.NotchWidth, "0", delegate(double v) { S.NotchWidth = (int)v; });
            Card("Kopan damla");
            Toggle("Ses, şarj, zamanlayıcı bildirimleri damla olarak kopsun", S.Droplet, delegate(bool v) { S.Droplet = v; });
            Toggle("Ara sıra kendiliğinden damlasın", S.IdleDrip, delegate(bool v) { S.IdleDrip = v; });
            Toggle("Erime: damla kopup düşsün ve sıçrasın (şarj ve boşta)", S.FxDrip, delegate(bool v) { S.FxDrip = v; });
            Toggle("Ateş böcekleri: bildirim gelince kopup geri dönsün", S.FxSwarm, delegate(bool v) { S.FxSwarm = v; });
            Toggle("İkiz küre: zamanlayıcı / kapalı mikrofon için ayrılsın", S.FxTwin, delegate(bool v) { S.FxTwin = v; });
            Toggle("Tam ekranda notch ve dock gizlensin", S.HideInFullScreen, delegate(bool v) { S.HideInFullScreen = v; });
            Toggle("Büyütülmüş pencerede notch çekilsin (üst kenarda bekleyince iner)", S.HideOnMaximized, delegate(bool v) { S.HideOnMaximized = v; });
            Toggle("Tam ekranda üst kenarda bekleyince notch insin", S.PeekInFullScreen, delegate(bool v) { S.PeekInFullScreen = v; });
            WrapPanel demo = Wrap();
            demo.Children.Add(Btn("Damlayı göster", delegate { App.Current_.ShowDroplet(); }));
            demo.Children.Add(Btn("Erime", delegate { App.Current_.ShowEffect(0); }));
            demo.Children.Add(Btn("Ateş böcekleri", delegate { App.Current_.ShowEffect(1); }));
            demo.Children.Add(Btn("İkiz küre", delegate { App.Current_.ShowEffect(2); }));
            Card("İçinde neler var?");
            TextBlock t = Theme.Label("Fareyi notch'un üzerine getir: saat, medya, Wi-Fi, Bluetooth, mikrofon, koyu tema, uyanık tutma, zamanlayıcı, ses, parlaklık, CPU / RAM / pil, hızlı işlemler ve dosya rafı açılır.", 13, Theme.Text);
            t.TextWrapping = TextWrapping.Wrap;
            card.Children.Add(t);
        }

        // Gorsel kucuk resmi (bellekte kucuk boyutta tutulur).
        Border Thumb(string file, double w, double h, bool selected, Action click)
        {
            BitmapImage bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.DecodePixelWidth = (int)(w * 1.6);
            bi.UriSource = new Uri(file);
            bi.EndInit();
            ImageBrush br = new ImageBrush(bi);
            br.Stretch = Stretch.UniformToFill;
            return Swatch(br, w, h, selected, click);
        }

        void Note_(string text)
        {
            TextBlock t = Theme.Label(text, 12, Theme.Dim);
            t.TextWrapping = TextWrapping.Wrap;
            t.Margin = new Thickness(0, 6, 0, 4);
            card.Children.Add(t);
        }

        void Gallery(Action<string> pick)
        {
            WrapPanel w = Wrap();
            foreach (ThemePack pack in ThemePack.All)
            {
                string file = pack.Image;
                if (System.IO.File.Exists(file)) w.Children.Add(Thumb(file, 176, 99, false, delegate { pick(file); }));
            }
            if (w.Children.Count == 0) Note_("Hazır görseller bulunamadı. Setup.exe ile kurduğunda burada görünür.");
        }

        void ThemesPage()
        {
            Card(null);
            Toggle("Temayı giriş (kilit) ekranına da uygula", lockToo, delegate(bool v) { lockToo = v; });
            Card("Hazır tema paketleri: tıkla, hepsi birden uygulansın");
            WrapPanel w = Wrap();
            foreach (ThemePack item in ThemePack.All)
            {
                ThemePack pack = item;
                StackPanel cell = new StackPanel();
                cell.Margin = new Thickness(0, 0, 4, 12);
                Action apply_ = delegate { App.Current_.ApplyTheme(pack, lockToo); Build(); };
                if (System.IO.File.Exists(pack.Image)) cell.Children.Add(Thumb(pack.Image, 244, 137, S.ThemeName == pack.Name, apply_));
                else cell.Children.Add(Swatch(new LinearGradientBrush(Theme.Parse(pack.Accent), Theme.Parse("#14162A"), 45), 244, 137, S.ThemeName == pack.Name, apply_));
                TextBlock name = Theme.Label(pack.Name, 14, Theme.Text);
                name.FontWeight = FontWeights.SemiBold;
                cell.Children.Add(name);
                cell.Children.Add(Theme.Label(pack.About, 12, Theme.Dim));
                w.Children.Add(cell);
            }
        }

        void LockPage()
        {
            Card("Şifre ekranının arkasında görünecek görsel");
            TextBlock state = Theme.Label("", 12.5, Theme.Accent);
            Action<string> set = delegate(string file)
            {
                state.Text = "Uygulanıyor...";
                LockScreen.Set(file, delegate(bool ok) { state.Text = ok ? "Uygulandı. Win + L ile bak." : "Uygulanamadı. Ayrıntı için log.txt dosyasına bak."; });
            };
            Gallery(set);
            WrapPanel w = Wrap();
            w.Children.Add(Btn("Kendi görselini seç", delegate
            {
                OpenFileDialog d = new OpenFileDialog();
                d.Filter = "Görseller|*.jpg;*.jpeg;*.png";
                if (d.ShowDialog(this) == true) set(d.FileName);
            }));
            w.Children.Add(Btn("Şimdi kilitle ve bak", delegate { Native.LockWorkStation(); }));
            card.Children.Add(state);

            Card("Şifre ekranında netlik (yönetici izni ister)");
            WrapPanel b = Wrap();
            b.Children.Add(Btn("Bulanıklığı kaldır", delegate { LockScreen.SetClear(true); }));
            b.Children.Add(Btn("Windows varsayılanı", delegate { LockScreen.SetClear(false); }));
            Note_("Windows, şifre kutusunun tasarımını uygulamaların değiştirmesine izin vermez. Burada arka plan görseli ve bulanıklık ayarlanır.");
        }

        void NotifyPage()
        {
            Card(null);
            Toggle("Bildirimleri Burxk tasarımıyla göster", S.NotifyEnabled, delegate(bool v) { S.NotifyEnabled = v; });
            Toggle("Rahatsız etme", S.DoNotDisturb, delegate(bool v) { S.DoNotDisturb = v; });
            Card("Deneme");
            WrapPanel w = Wrap();
            w.Children.Add(Btn("Örnek bildirim", delegate
            {
                Note n = new Note();
                n.App = "Burxk"; n.AppId = ""; n.Title = "Merhaba"; n.Body = "Bildirimlerin artık böyle görünecek."; n.Time = DateTime.Now;
                App.Current_.ShowToast(n);
            }));
            w.Children.Add(Btn("Bildirim panelini aç", delegate { App.Current_.ToggleNotifications(); }));
            Card("Aynı bildirim iki kez görünmesin");
            Note_("Windows kendi açılır penceresini de göstermeye devam eder. Kapatmak için Windows bildirim ayarlarında uygulamanın 'Bildirim başlığı' seçeneğini kapat; bildirim merkezi açık kalsın.");
            WrapPanel a = Wrap();
            a.Children.Add(Btn("Windows bildirim ayarları", delegate { Shell.Open("ms-settings:notifications"); }));
        }

        void WallpaperPage()
        {
            Card("3D duvar kağıtları");
            Gallery(delegate(string file) { Wallpaper.Set(file); });

            Card("Yerleşim (sonraki duvar kağıdında uygulanır)");
            WrapPanel styles = Wrap();
            string[] ids = { "fill", "fit", "stretch", "center", "tile", "span" };
            string[] names = { "Doldur", "Sığdır", "Uzat", "Ortala", "Döşe", "Yay" };
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                Border b = Btn(names[i], delegate { S.WallpaperStyle = id; S.Save(); Build(); });
                if (S.WallpaperStyle == id) b.BorderBrush = Theme.Accent;
                b.BorderThickness = new Thickness(S.WallpaperStyle == id ? 2 : 0);
                styles.Children.Add(b);
            }

            Card("Hazır degradeler (tıkla, uygulansın)");
            WrapPanel g = Wrap();
            string[] pairs = { "#1B1F3B,#6C8CFF", "#2B1055,#FF5C8A", "#0F2027,#2C9A8F", "#FF7A45,#6A1B9A", "#0B0C10,#3A3F4B", "#134E5E,#A8E063", "#232526,#B8860B", "#00264D,#17B8C4" };
            foreach (string p in pairs)
            {
                string[] c = p.Split(',');
                LinearGradientBrush br = new LinearGradientBrush(Theme.Parse(c[0]), Theme.Parse(c[1]), 45);
                g.Children.Add(Swatch(br, 130, 74, false, delegate { Wallpaper.Gradient(c[0], c[1]); }));
            }

            Card("Kendi görsellerin");
            WrapPanel w = Wrap();
            w.Children.Add(Btn("Görsel seç", delegate
            {
                OpenFileDialog d = new OpenFileDialog();
                d.Filter = "Görseller|*.jpg;*.jpeg;*.png;*.bmp";
                if (d.ShowDialog(this) == true) Wallpaper.Set(d.FileName);
            }));
            w.Children.Add(Btn("Klasör seç", delegate
            {
                WF.FolderBrowserDialog d = new WF.FolderBrowserDialog();
                if (d.ShowDialog() == WF.DialogResult.OK) { S.SlideFolder = d.SelectedPath; Later(); Build(); }
            }));
            w.Children.Add(Btn("Eski duvar kağıdıma dön", delegate { S.SlideMinutes = 0; Later(); Wallpaper.Restore(); Build(); }));
            List<string> images = Wallpaper.Images(S.SlideFolder);
            if (images.Count > 0)
            {
                WrapPanel thumbs = Wrap();
                for (int i = 0; i < images.Count && i < 24; i++)
                {
                    string file = images[i];
                    try
                    {
                        BitmapImage bi = new BitmapImage();
                        bi.BeginInit();
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.DecodePixelWidth = 240;
                        bi.UriSource = new Uri(file);
                        bi.EndInit();
                        ImageBrush br = new ImageBrush(bi);
                        br.Stretch = Stretch.UniformToFill;
                        thumbs.Children.Add(Swatch(br, 130, 74, false, delegate { Wallpaper.Set(file); }));
                    }
                    catch (Exception ex) { Log.Write(ex); }
                }
                Range("Slayt gösterisi (dakika, 0 = kapalı)", 0, 120, 5, S.SlideMinutes, "0", delegate(double v) { S.SlideMinutes = (int)v; });
            }
        }
    }
}
