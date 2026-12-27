using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Xml;
using IOPath = System.IO.Path;

namespace NotchDock
{
    public class Note
    {
        public string AppId, App, Title, Body;
        public DateTime Time;
        public long Stamp;
    }

    // Windows bildirim veritabanini (salt okunur) izler. Yerlesik winsqlite3 kullanilir.
    public static class Notifications
    {
        [DllImport("winsqlite3.dll")] static extern int sqlite3_open_v2(byte[] file, out IntPtr db, int flags, IntPtr vfs);
        [DllImport("winsqlite3.dll")] static extern int sqlite3_close(IntPtr db);
        [DllImport("winsqlite3.dll")] static extern int sqlite3_busy_timeout(IntPtr db, int ms);
        [DllImport("winsqlite3.dll")] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int bytes, out IntPtr stmt, IntPtr tail);
        [DllImport("winsqlite3.dll")] static extern int sqlite3_step(IntPtr stmt);
        [DllImport("winsqlite3.dll")] static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport("winsqlite3.dll")] static extern long sqlite3_column_int64(IntPtr stmt, int col);
        [DllImport("winsqlite3.dll")] static extern IntPtr sqlite3_column_blob(IntPtr stmt, int col);
        [DllImport("winsqlite3.dll")] static extern int sqlite3_column_bytes(IntPtr stmt, int col);

        public static readonly List<Note> History = new List<Note>();
        public static int Unread;
        public static event Action<Note> Arrived;
        public static event Action Changed;

        public static string Database = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Microsoft\Windows\Notifications\wpndatabase.db");

        static DispatcherTimer timer;
        static long last;
        static bool primed;
        static int working;

        public static void Start()
        {
            if (timer != null) return;
            timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromMilliseconds(1500);
            timer.Tick += delegate { Poll(); };
            timer.Start();
            Poll();
        }

        static void Poll()
        {
            if (!App.Settings.NotifyEnabled || Interlocked.Exchange(ref working, 1) == 1) return;
            Dispatcher ui = Dispatcher.CurrentDispatcher;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<Note> found = null;
                try { found = Read(last); }
                catch (Exception ex) { Log.Write(ex); }
                ui.BeginInvoke(new Action(delegate
                {
                    working = 0;
                    if (found == null) return;
                    foreach (Note n in found)
                    {
                        if (n.Stamp > last) last = n.Stamp;
                        n.App = NameFor(n.AppId);
                        History.Insert(0, n);
                        if (primed) { Unread++; if (Arrived != null) Arrived(n); }
                    }
                    primed = true;
                    while (History.Count > 40) History.RemoveAt(History.Count - 1);
                    if (found.Count > 0 && Changed != null) Changed();
                }));
            });
        }

        static byte[] Utf8(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }

        static string Text(IntPtr stmt, int col)
        {
            IntPtr p = sqlite3_column_blob(stmt, col);
            int n = sqlite3_column_bytes(stmt, col);
            if (p == IntPtr.Zero || n <= 0) return "";
            byte[] data = new byte[n];
            Marshal.Copy(p, data, 0, n);
            return Encoding.UTF8.GetString(data);
        }

        // "after" degerinden yeni bildirimler, eskiden yeniye.
        public static List<Note> Read(long after)
        {
            List<Note> list = new List<Note>();
            if (!File.Exists(Database)) return list;
            IntPtr db, stmt = IntPtr.Zero;
            if (sqlite3_open_v2(Utf8(Database), out db, 1, IntPtr.Zero) != 0) { sqlite3_close(db); return list; }
            try
            {
                sqlite3_busy_timeout(db, 300);
                string sql = "SELECT h.PrimaryId, n.Payload, n.ArrivalTime FROM Notification n JOIN NotificationHandler h ON h.RecordId = n.HandlerId " +
                             "WHERE n.Type = 'toast' AND n.ArrivalTime > " + after + " ORDER BY n.ArrivalTime DESC LIMIT 25";
                if (sqlite3_prepare_v2(db, Utf8(sql), -1, out stmt, IntPtr.Zero) != 0) return list;
                while (sqlite3_step(stmt) == 100)
                {
                    Note n = Parse(Text(stmt, 1));
                    if (n == null) continue;
                    n.AppId = Text(stmt, 0);
                    n.Stamp = sqlite3_column_int64(stmt, 2);
                    try { n.Time = DateTime.FromFileTime(n.Stamp); }
                    catch (ArgumentException) { n.Time = DateTime.Now; }
                    list.Add(n);
                }
            }
            finally
            {
                if (stmt != IntPtr.Zero) sqlite3_finalize(stmt);
                sqlite3_close(db);
            }
            list.Reverse();
            return list;
        }

        static Note Parse(string xml)
        {
            try
            {
                XmlDocument d = new XmlDocument();
                d.XmlResolver = null;
                d.LoadXml(xml.TrimStart('\uFEFF'));
                XmlNodeList texts = d.SelectNodes("//*[local-name()='binding']/*[local-name()='text' or local-name()='group']//descendant-or-self::*[local-name()='text']");
                List<string> parts = new List<string>();
                foreach (XmlNode t in texts)
                {
                    string s = t.InnerText.Trim();
                    if (s.Length > 0 && !s.StartsWith("ms-resource:") && !parts.Contains(s)) parts.Add(s);
                }
                if (parts.Count == 0) return null;
                Note n = new Note();
                n.Title = parts[0];
                n.Body = parts.Count > 1 ? string.Join("\n", parts.GetRange(1, parts.Count - 1).ToArray()) : "";
                return n;
            }
            catch (XmlException) { return null; }
        }

        static string NameFor(string id)
        {
            foreach (KeyValuePair<string, string> a in Shell.Apps())
                if (a.Value.EndsWith("\\" + id, StringComparison.OrdinalIgnoreCase)) return a.Key;
            string s = id;
            int bang = s.IndexOf('!');
            if (bang > 0) s = s.Substring(0, bang);
            int under = s.IndexOf('_');
            if (under > 0) s = s.Substring(0, under);
            int dot = s.LastIndexOf('.');
            if (dot >= 0 && dot < s.Length - 1) s = s.Substring(dot + 1);
            return s;
        }

        public static void Clear()
        {
            History.Clear(); Unread = 0;
            if (Changed != null) Changed();
        }

        public static void MarkRead()
        {
            Unread = 0;
            if (Changed != null) Changed();
        }

        // Cam bildirim karti (acilir pencere ve panel ortak kullanir).
        public static Grid Card(Note n, Action close)
        {
            Grid g = new Grid();
            Border bg = new Border();
            bg.CornerRadius = new CornerRadius(18);
            bg.Background = Fx.Glass(Color.FromRgb(14, 16, 28), 0.88);
            bg.BorderBrush = Fx.Neon(0.55);
            bg.BorderThickness = new Thickness(1);
            g.Children.Add(bg);
            Border streak = Glassy.Streak();
            streak.CornerRadius = new CornerRadius(18);
            g.Children.Add(streak);

            DockPanel row = new DockPanel();
            row.Margin = new Thickness(14, 12, 10, 14);
            FrameworkElement icon;
            ImageSource src = string.IsNullOrEmpty(n.AppId) ? null : Native.Icon("shell:AppsFolder\\" + n.AppId);
            if (src != null) { Image img = new Image(); img.Source = src; icon = img; }
            else icon = Fx.Logo(34);
            icon.Width = icon.Height = 34;
            icon.VerticalAlignment = VerticalAlignment.Top;
            icon.Margin = new Thickness(0, 2, 12, 0);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);

            StackPanel text = new StackPanel();
            DockPanel head = new DockPanel();
            Border x = Theme.Button(Theme.Glyph(0xE8BB, 9, Brushes.White), Brushes.Transparent, Theme.Brush("#33FFFFFF"), close);
            x.Padding = new Thickness(6, 4, 6, 4);
            x.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; };
            DockPanel.SetDock(x, Dock.Right);
            head.Children.Add(x);
            TextBlock app = Theme.Label(n.App + "  ·  " + n.Time.ToString("HH:mm"), 11, Theme.Brush("#AEB4C8"));
            app.TextTrimming = TextTrimming.CharacterEllipsis;
            head.Children.Add(app);
            text.Children.Add(head);
            TextBlock title = Theme.Label(n.Title, 13.5, Brushes.White);
            title.FontWeight = FontWeights.SemiBold;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            text.Children.Add(title);
            if (n.Body.Length > 0)
            {
                TextBlock body = Theme.Label(n.Body, 12.5, Theme.Brush("#D3D7E6"));
                body.TextWrapping = TextWrapping.Wrap;
                body.TextTrimming = TextTrimming.CharacterEllipsis;
                body.MaxHeight = 52;
                body.Margin = new Thickness(0, 2, 6, 0);
                text.Children.Add(body);
            }
            row.Children.Add(text);
            g.Children.Add(row);
            return g;
        }

        public static void OpenApp(Note n)
        {
            if (!string.IsNullOrEmpty(n.AppId) && n.AppId.Contains("!")) Shell.Open("shell:AppsFolder\\" + n.AppId);
        }
    }

    // Sag ust kosede suzulerek gelen bildirim kartlari.
    public class ToastWindow : OverlayWindow
    {
        readonly StackPanel stack = new StackPanel();
        readonly DispatcherTimer top = new DispatcherTimer();

        public ToastWindow()
        {
            Width = 404;
            Height = SystemParameters.WorkArea.Height;
            Left = SystemParameters.PrimaryScreenWidth - Width;
            Top = 0;
            stack.Margin = new Thickness(12, 44, 14, 0);
            stack.VerticalAlignment = VerticalAlignment.Top;
            Content = stack;
            top.Interval = TimeSpan.FromMilliseconds(500);
            top.Tick += delegate { if (stack.Children.Count > 0) KeepOnTop(); else Hide(); };
            top.Start();
            Closing += delegate { top.Stop(); };
        }

        public void Push(Note n)
        {
            if (!IsVisible) Show();
            Grid holder = new Grid();
            holder.Margin = new Thickness(0, 0, 0, 10);
            holder.Cursor = Cursors.Hand;
            TranslateTransform move = new TranslateTransform(420, 0);
            holder.RenderTransform = move;
            bool gone = false;
            DispatcherTimer life = new DispatcherTimer();
            life.Interval = TimeSpan.FromSeconds(6);
            Action dismiss = delegate
            {
                if (gone) return;
                gone = true;
                life.Stop();
                DoubleAnimation outX = Fx.To(420, 420);
                outX.Completed += delegate { stack.Children.Remove(holder); };
                move.BeginAnimation(TranslateTransform.XProperty, outX);
                holder.BeginAnimation(OpacityProperty, Fx.To(0, 420));
            };
            holder.Children.Add(Notifications.Card(n, dismiss));
            holder.MouseEnter += delegate { life.Stop(); };
            holder.MouseLeave += delegate { if (!gone) life.Start(); };
            holder.MouseLeftButtonUp += delegate { Notifications.OpenApp(n); dismiss(); };
            life.Tick += delegate { dismiss(); };
            stack.Children.Insert(0, holder);
            while (stack.Children.Count > 4) stack.Children.RemoveAt(stack.Children.Count - 1);
            move.BeginAnimation(TranslateTransform.XProperty, Fx.To(0, 650));
            life.Start();
        }
    }

    // Sagdan acilan bildirim paneli.
    public class NotificationPanel : Window
    {
        readonly StackPanel list = new StackPanel();
        readonly TranslateTransform move = new TranslateTransform(440, 0);
        readonly Image backdrop = Glassy.Backdrop(20);
        bool closing;

        public NotificationPanel()
        {
            Title = "Burxk Bildirimler";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            Theme.Resources();
            double bottom = App.Settings.DockEnabled ? App.Settings.IconSize + App.Settings.DockMargin + 26 : 12;
            Width = 420;
            Height = SystemParameters.PrimaryScreenHeight - bottom - 8;
            Left = SystemParameters.PrimaryScreenWidth - Width;
            Top = 8;

            Grid root = new Grid();
            root.Margin = new Thickness(12, 4, 14, 8);
            root.RenderTransform = move;
            root.Children.Add(Glassy.Halo(new CornerRadius(24), App.Settings.Neon));
            Grid back = new Grid();
            Fx.Round(back, 24);
            back.Children.Add(backdrop);
            Border tint = new Border();
            tint.Background = Fx.Glass(Color.FromRgb(12, 14, 26), 0.74);
            back.Children.Add(tint);
            back.Children.Add(Fx.Liquid(24, 0.14));
            back.Children.Add(Glassy.Streak());
            root.Children.Add(back);
            Border edge = new Border();
            edge.CornerRadius = new CornerRadius(24);
            edge.BorderThickness = new Thickness(1.2);
            edge.BorderBrush = Fx.Neon(0.7);
            edge.IsHitTestVisible = false;
            root.Children.Add(edge);

            DockPanel main = new DockPanel();
            main.Margin = new Thickness(16, 18, 16, 14);
            DockPanel head = new DockPanel();
            head.Margin = new Thickness(4, 0, 0, 12);
            Border clear = Theme.Button(Theme.Label("Temizle", 12, Brushes.White), Theme.Brush("#22FFFFFF"), Theme.Brush("#44FFFFFF"), delegate { Notifications.Clear(); Fill(); });
            DockPanel.SetDock(clear, Dock.Right);
            head.Children.Add(clear);
            Border quiet = null;
            TextBlock quietText = Theme.Label("", 12, Brushes.White);
            Action paint = delegate { quietText.Text = App.Settings.DoNotDisturb ? "Rahatsız etme: açık" : "Rahatsız etme: kapalı"; };
            quiet = Theme.Button(quietText, Theme.Brush("#22FFFFFF"), Theme.Brush("#44FFFFFF"), delegate
            {
                App.Settings.DoNotDisturb = !App.Settings.DoNotDisturb;
                App.Settings.Save(); paint();
            });
            paint();
            quiet.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(quiet, Dock.Right);
            head.Children.Add(quiet);
            TextBlock title = Theme.Label("Bildirimler", 20, Brushes.White);
            title.FontWeight = FontWeights.SemiBold;
            head.Children.Add(title);
            DockPanel.SetDock(head, Dock.Top);
            main.Children.Add(head);
            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            scroll.Content = list;
            main.Children.Add(scroll);
            root.Children.Add(main);
            Content = root;

            Deactivated += delegate { if (!SelfTest.Active) Dismiss(); };
            PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Escape) Dismiss(); };
            Closing += delegate { closing = true; };
            Loaded += delegate
            {
                Fill();
                Notifications.MarkRead();
                move.BeginAnimation(TranslateTransform.XProperty, Fx.To(0, 620));
                Activate();
            };
        }

        public void Prepare()
        {
            backdrop.Source = Glassy.Capture(new Rect(Left, Top, Width, Height));
        }

        public void Dismiss()
        {
            if (closing) return;
            closing = true;
            DoubleAnimation a = Fx.To(440, 360);
            a.Completed += delegate { Close(); };
            move.BeginAnimation(TranslateTransform.XProperty, a);
        }

        void Fill()
        {
            list.Children.Clear();
            if (Notifications.History.Count == 0)
            {
                TextBlock empty = Theme.Label("Yeni bildirim yok", 14, Theme.Brush("#AEB4C8"));
                empty.HorizontalAlignment = HorizontalAlignment.Center;
                empty.Margin = new Thickness(0, 80, 0, 0);
                list.Children.Add(empty);
                return;
            }
            int i = 0;
            foreach (Note item in Notifications.History)
            {
                Note n = item;
                Grid card = Notifications.Card(n, delegate { Notifications.History.Remove(n); Fill(); });
                card.Margin = new Thickness(0, 0, 0, 10);
                card.MouseLeftButtonUp += delegate { Notifications.OpenApp(n); };
                list.Children.Add(card);
                Fx.Appear(card, 22, 520, Math.Min(i++, 8) * 45);
            }
        }
    }
}
