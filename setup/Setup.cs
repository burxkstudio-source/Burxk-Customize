using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using IOPath = System.IO.Path;

[assembly: AssemblyTitle("Burxk Customizing Setup")]
[assembly: AssemblyProduct("Burxk Customizing")]
[assembly: AssemblyVersion("3.1.0.0")]

namespace BurxkSetup
{
    // Tek dosyalik kurulum. "/silent" sessiz kurar, "--uninstall" kaldirir.
    public class Program : Window
    {
        const string Brand = "Burxk Customizing";
        const string Name_ = "BurxkCustomizing";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\BurxkCustomizing";

        static string Target { get { return IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\" + Name_); } }
        static string Exe { get { return IOPath.Combine(Target, Name_ + ".exe"); } }

        static string Link(Environment.SpecialFolder folder) { return IOPath.Combine(Environment.GetFolderPath(folder), Brand + ".lnk"); }

        [STAThread]
        public static int Main(string[] args)
        {
            bool silent = Array.IndexOf(args, "/silent") >= 0;
            bool uninstall = Array.IndexOf(args, "--uninstall") >= 0;
            if (silent)
            {
                try
                {
                    if (uninstall) Uninstall(); else Install(true, false, delegate { });
                    return 0;
                }
                catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            }
            if (uninstall)
            {
                if (MessageBox.Show(Brand + " kaldırılsın mı?", Brand, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return 0;
                try { Uninstall(); MessageBox.Show("Kaldırıldı.", Brand); return 0; }
                catch (Exception ex) { MessageBox.Show(ex.Message, Brand); return 1; }
            }
            new Application().Run(new Program());
            return 0;
        }

        // ---------- kurulum adimlari ----------
        static void Restore(string exe)
        {
            using (Process p = Process.Start(exe, "--restore")) p.WaitForExit(10000);
        }

        // Calisan surumu kapatip gorev cubugunu geri getirir.
        static void StopApp()
        {
            foreach (string name in new string[] { Name_, "NotchDock" })
                foreach (Process p in Process.GetProcessesByName(name))
                {
                    string path = null;
                    try { path = p.MainModule.FileName; p.Kill(); p.WaitForExit(5000); }
                    catch (Exception) { }
                    if (path != null && File.Exists(path)) Restore(path);
                }
        }

        static void Extract(string resource, string file)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            {
                if (s == null) throw new InvalidOperationException("Eksik kaynak: " + resource);
                using (FileStream f = File.Create(file)) s.CopyTo(f);
            }
        }

        static void Shortcut(string link)
        {
            object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            object s = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
            s.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, s, new object[] { Exe });
            s.GetType().InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, s, new object[] { Target });
            s.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, s, null);
        }

        static void Install(bool desktop, bool startup, Action<double> progress)
        {
            progress(0.1);
            StopApp();
            progress(0.25);
            Directory.CreateDirectory(IOPath.Combine(Target, "wallpapers"));
            Extract("app.exe", Exe);
            progress(0.45);
            foreach (string r in Assembly.GetExecutingAssembly().GetManifestResourceNames())
                if (r.StartsWith("wallpaper.")) Extract(r, IOPath.Combine(Target, "wallpapers", r.Substring("wallpaper.".Length)));
            progress(0.7);
            string uninstaller = IOPath.Combine(Target, "Uninstall.exe");
            File.Copy(Assembly.GetExecutingAssembly().Location, uninstaller, true);
            if (desktop) Shortcut(Link(Environment.SpecialFolder.DesktopDirectory));
            Shortcut(Link(Environment.SpecialFolder.Programs));
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                k.DeleteValue("NotchDock", false);
                if (startup) k.SetValue(Name_, "\"" + Exe + "\"");
                else k.DeleteValue(Name_, false);
            }
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", Brand);
                k.SetValue("DisplayVersion", "3.1.0");
                k.SetValue("Publisher", "Burxk Studio");
                k.SetValue("DisplayIcon", Exe);
                k.SetValue("InstallLocation", Target);
                k.SetValue("UninstallString", "\"" + uninstaller + "\" --uninstall");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            progress(1);
        }

        static void Uninstall()
        {
            StopApp();
            if (File.Exists(Exe)) Restore(Exe);
            File.Delete(Link(Environment.SpecialFolder.DesktopDirectory));
            File.Delete(Link(Environment.SpecialFolder.Programs));
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) k.DeleteValue(Name_, false);
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
            // Kaldirici kendi klasorunde calisiyor olabilir: silme islemi kisa bir gecikmeyle yapilir.
            ProcessStartInfo i = new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"" + Target + "\"");
            i.CreateNoWindow = true; i.UseShellExecute = false;
            i.WorkingDirectory = IOPath.GetTempPath();
            Process.Start(i);
        }

        // ---------- arayuz ----------
        static SolidColorBrush Solid(string c) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); }

        static LinearGradientBrush Neon()
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0, 0); b.EndPoint = new Point(1, 1);
            b.GradientStops.Add(new GradientStop(Color.FromRgb(34, 228, 255), 0));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(124, 92, 255), 0.5));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(255, 79, 216), 1));
            return b;
        }

        static TextBlock Text(string s, double size, string color)
        {
            TextBlock t = new TextBlock();
            t.Text = s; t.FontSize = size; t.Foreground = Solid(color);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Center;
            return t;
        }

        readonly Border bar = new Border();
        TextBlock status, buttonText;
        Border button;
        bool busy, done;

        Program()
        {
            Title = Brand + " Kurulum";
            Width = 520; Height = 620;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");

            Grid root = new Grid();
            root.Margin = new Thickness(18);
            Border back = new Border();
            back.CornerRadius = new CornerRadius(28);
            back.Background = new LinearGradientBrush(Color.FromRgb(20, 22, 40), Color.FromRgb(8, 9, 16), 90);
            back.BorderBrush = Neon(); back.BorderThickness = new Thickness(1.3);
            DropShadowEffect shadow = new DropShadowEffect();
            shadow.Color = Color.FromRgb(124, 92, 255); shadow.BlurRadius = 28; shadow.ShadowDepth = 0; shadow.Opacity = 0.7;
            back.Effect = shadow;
            root.Children.Add(back);

            StackPanel p = new StackPanel();
            p.Margin = new Thickness(40, 40, 40, 30);
            BitmapImage logo = new BitmapImage();
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
            {
                logo.BeginInit(); logo.CacheOption = BitmapCacheOption.OnLoad; logo.StreamSource = s; logo.EndInit();
            }
            Image img = new Image();
            img.Source = logo; img.Width = img.Height = 104;
            p.Children.Add(img);
            TextBlock title = Text(Brand, 28, "#FFFFFF");
            title.FontWeight = FontWeights.Bold; title.Margin = new Thickness(0, 12, 0, 0);
            p.Children.Add(title);
            TextBlock sub = Text("Sürüm 3.1.0  ·  Dock · Notch · Başlat · Temalar", 13, "#9298A8");
            sub.Margin = new Thickness(0, 4, 0, 24);
            p.Children.Add(sub);

            CheckBox desktop = Option("Masaüstü kısayolu");
            CheckBox startup = Option("Windows ile birlikte başlat");
            CheckBox launch = Option("Kurulunca hemen aç");
            p.Children.Add(desktop); p.Children.Add(startup); p.Children.Add(launch);

            Grid track = new Grid();
            track.Height = 8; track.Margin = new Thickness(0, 28, 0, 10);
            Border trackBack = new Border();
            trackBack.CornerRadius = new CornerRadius(4); trackBack.Background = Solid("#22FFFFFF");
            bar.CornerRadius = new CornerRadius(4); bar.Background = Neon();
            bar.HorizontalAlignment = HorizontalAlignment.Left; bar.Width = 0;
            track.Children.Add(trackBack); track.Children.Add(bar);
            p.Children.Add(track);
            status = Text("Kuruluma hazır", 12.5, "#9298A8");
            status.Height = 40;
            p.Children.Add(status);

            buttonText = Text("Kur", 16, "#FFFFFF");
            buttonText.FontWeight = FontWeights.SemiBold;
            button = new Border();
            button.CornerRadius = new CornerRadius(16); button.Background = Neon();
            button.Padding = new Thickness(0, 13, 0, 13); button.Cursor = Cursors.Hand;
            button.Child = buttonText;
            // Onemli: basma olayi pencereye gitmesin; yoksa DragMove tiklamayi yutar.
            button.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; };
            button.MouseEnter += delegate { button.Opacity = 0.88; };
            button.MouseLeave += delegate { button.Opacity = 1; };
            button.MouseLeftButtonUp += delegate
            {
                if (done) { Close(); return; }
                if (busy) return;
                Start(desktop.IsChecked == true, startup.IsChecked == true, launch.IsChecked == true);
            };
            p.Children.Add(button);
            root.Children.Add(p);

            TextBlock x = Text("✕", 15, "#C9CCDA");
            x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top;
            x.Margin = new Thickness(0, 16, 20, 0); x.Padding = new Thickness(6); x.Cursor = Cursors.Hand;
            x.Background = Brushes.Transparent;
            x.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; };
            x.MouseLeftButtonUp += delegate { if (!busy) Close(); };
            root.Children.Add(x);
            Content = root;

            MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            Loaded += delegate { root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(500))); };
        }

        CheckBox Option(string text)
        {
            CheckBox c = new CheckBox();
            c.Content = text; c.IsChecked = true;
            c.Foreground = Solid("#F4F5F8"); c.FontSize = 14;
            c.Margin = new Thickness(0, 7, 0, 7);
            c.VerticalContentAlignment = VerticalAlignment.Center;
            return c;
        }

        void Move(double ratio)
        {
            DoubleAnimation a = new DoubleAnimation(404 * ratio, TimeSpan.FromMilliseconds(500));
            a.EasingFunction = new SineEase();
            bar.BeginAnimation(WidthProperty, a);
        }

        void Start(bool desktop, bool startup, bool launch)
        {
            busy = true;
            status.Text = "Kuruluyor...";
            Thread t = new Thread(delegate()
            {
                Exception error = null;
                try { Install(desktop, startup, delegate(double v) { Dispatcher.BeginInvoke(new Action(delegate { Move(v); })); }); }
                catch (Exception ex) { error = ex; }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    busy = false;
                    if (error != null) { status.Text = error.Message; Move(0); return; }
                    done = true;
                    status.Text = "Kurulum tamamlandı ✓";
                    buttonText.Text = "Bitti";
                    if (launch) Process.Start(Exe);
                }));
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
        }
    }
}
