using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using IOPath = System.IO.Path;

namespace NotchDock
{
    public class Settings
    {
        public bool DockEnabled = true;
        public int IconSize = 48;
        public double Magnification = 1.6;
        public double DockOpacity = 0.78;
        public int DockRadius = 22;
        public int DockMargin = 8;
        public bool DockAutoHide = false;
        public bool ReserveSpace = true;
        public bool ShowRunning = true;
        public bool ShowStart = true;
        public bool ShowTrash = true;
        public bool HideTaskbar = false;
        public List<string> Pinned = new List<string>();

        public bool NotchEnabled = true;
        public int NotchWidth = 210;
        public bool NotchSeconds = false;
        public bool NotchAutoHide = false;
        public List<string> Shelf = new List<string>();

        public double Neon = 0.7;
        public bool Liquid = true;
        public bool WinKeyMenu = true;
        public bool Droplet = true;
        public bool FxDrip = true;
        public bool FxSwarm = true;
        public bool FxTwin = true;
        public bool HideInFullScreen = true;
        public bool PeekInFullScreen = false;
        public bool HideOnMaximized = true;
        public bool IdleDrip = true;
        public List<string> StartPinned = new List<string>();
        public bool NotifyEnabled = true;
        public bool DoNotDisturb = false;
        public string ThemeName = "";

        public string Accent = "#7C5CFF";
        public bool LightTheme = false;

        public string WallpaperStyle = "fill";
        public string SlideFolder = "";
        public int SlideMinutes = 0;
        public string OriginalWallpaper = null;

        public int TaskbarState = -1;
        public bool FirstRun = true;

        public static string Folder
        {
            get
            {
                string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string d = IOPath.Combine(roaming, "BurxkCustomizing");
                if (!Directory.Exists(d))
                {
                    Directory.CreateDirectory(d);
                    // Onceki surumun ayarlarini tasi.
                    string old = IOPath.Combine(roaming, "NotchDock", "settings.json");
                    if (File.Exists(old)) File.Copy(old, IOPath.Combine(d, "settings.json"));
                }
                return d;
            }
        }

        static string FilePath { get { return IOPath.Combine(Folder, "settings.json"); } }

        public static Settings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    Settings s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(FilePath));
                    if (s != null)
                    {
                        if (s.Pinned == null) s.Pinned = new List<string>();
                        if (s.Shelf == null) s.Shelf = new List<string>();
                        if (s.StartPinned == null) s.StartPinned = new List<string>();
                        return s;
                    }
                }
            }
            catch (Exception ex) { Log.Write(ex); }
            return new Settings();
        }

        public void Save()
        {
            try { File.WriteAllText(FilePath, new JavaScriptSerializer().Serialize(this)); }
            catch (Exception ex) { Log.Write(ex); }
        }
    }

    public static class Log
    {
        public static void Write(Exception ex)
        {
            try { File.AppendAllText(IOPath.Combine(Settings.Folder, "log.txt"), DateTime.Now + " " + ex + Environment.NewLine); }
            catch { }
        }
    }

    public static class Theme
    {
        public static Settings S { get { return App.Settings; } }

        public static Color Parse(string hex)
        {
            try { return (Color)ColorConverter.ConvertFromString(hex); }
            catch { return Color.FromRgb(108, 140, 255); }
        }

        public static SolidColorBrush Brush(Color c) { SolidColorBrush b = new SolidColorBrush(c); b.Freeze(); return b; }
        public static SolidColorBrush Brush(string hex) { return Brush(Parse(hex)); }
        public static SolidColorBrush Accent { get { return Brush(S.Accent); } }
        public static SolidColorBrush Text { get { return Brush(S.LightTheme ? "#16181D" : "#F4F5F8"); } }
        public static SolidColorBrush Dim { get { return Brush(S.LightTheme ? "#6B7080" : "#9298A8"); } }
        public static SolidColorBrush Window { get { return Brush(S.LightTheme ? "#F3F4F8" : "#111318"); } }
        public static SolidColorBrush Card { get { return Brush(S.LightTheme ? "#FFFFFF" : "#1A1D24"); } }
        public static SolidColorBrush Soft { get { return Brush(S.LightTheme ? "#E6E8EF" : "#272B35"); } }

        public static readonly FontFamily UiFont = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        public static TextBlock Label(string text, double size, Brush color)
        {
            TextBlock t = new TextBlock();
            t.Text = text; t.FontSize = size; t.Foreground = color; t.FontFamily = UiFont;
            t.VerticalAlignment = VerticalAlignment.Center;
            return t;
        }

        public static TextBlock Glyph(int code, double size, Brush color)
        {
            TextBlock t = Label(((char)code).ToString(), size, color);
            t.FontFamily = IconFont;
            t.HorizontalAlignment = HorizontalAlignment.Center;
            return t;
        }

        // Yuvarlak koseli, uzerine gelince parlayan dugme.
        public static Border Button(UIElement content, Brush normal, Brush hover, Action click)
        {
            Border b = new Border();
            b.Background = normal; b.CornerRadius = new CornerRadius(10);
            b.Padding = new Thickness(12, 7, 12, 7); b.Cursor = System.Windows.Input.Cursors.Hand;
            b.Child = content;
            b.MouseEnter += delegate { b.Background = hover; };
            b.MouseLeave += delegate { b.Background = normal; };
            b.MouseLeftButtonUp += delegate { try { click(); } catch (Exception ex) { Log.Write(ex); } };
            return b;
        }

        public static void Resources()
        {
            string xaml = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
 <Style TargetType='Slider'>
  <Setter Property='Focusable' Value='False'/>
  <Setter Property='IsMoveToPointEnabled' Value='True'/>
  <Setter Property='Template'><Setter.Value>
   <ControlTemplate TargetType='Slider'>
    <Grid Height='22' Background='Transparent'>
     <Border Height='5' CornerRadius='3' Background='#55808899' VerticalAlignment='Center'/>
     <Track x:Name='PART_Track'>
      <Track.DecreaseRepeatButton>
       <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
        <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>
         <Grid Background='Transparent'><Border Height='5' CornerRadius='3' Background='ACCENT' VerticalAlignment='Center'/></Grid>
        </ControlTemplate></RepeatButton.Template>
       </RepeatButton>
      </Track.DecreaseRepeatButton>
      <Track.IncreaseRepeatButton>
       <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>
        <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template>
       </RepeatButton>
      </Track.IncreaseRepeatButton>
      <Track.Thumb>
       <Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
        <Ellipse Width='14' Height='14' Fill='White' Stroke='#33000000'/>
       </ControlTemplate></Thumb.Template></Thumb>
      </Track.Thumb>
     </Track>
    </Grid>
   </ControlTemplate>
  </Setter.Value></Setter>
 </Style>
 <Style TargetType='ContextMenu'>
  <Setter Property='Template'><Setter.Value>
   <ControlTemplate TargetType='ContextMenu'>
    <Border Background='#F21C1F27' BorderBrush='#33FFFFFF' BorderThickness='1' CornerRadius='10' Padding='5' MinWidth='190'>
     <StackPanel IsItemsHost='True'/>
    </Border>
   </ControlTemplate>
  </Setter.Value></Setter>
 </Style>
 <Style TargetType='MenuItem'>
  <Setter Property='Template'><Setter.Value>
   <ControlTemplate TargetType='MenuItem'>
    <Border x:Name='bg' CornerRadius='6' Padding='10,6' Background='Transparent'>
     <ContentPresenter ContentSource='Header'/>
    </Border>
    <ControlTemplate.Triggers>
     <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='bg' Property='Background' Value='ACCENT'/></Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate>
  </Setter.Value></Setter>
  <Setter Property='Foreground' Value='#F4F5F8'/>
 </Style>
</ResourceDictionary>";
            Color c = Parse(S.Accent);
            xaml = xaml.Replace("ACCENT", string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B));
            Application.Current.Resources = (ResourceDictionary)XamlReader.Parse(xaml);
        }

        public static MenuItem Item(string header, Action action)
        {
            MenuItem m = new MenuItem();
            TextBlock t = new TextBlock();
            t.Text = header; t.MaxWidth = 320; t.TextTrimming = TextTrimming.CharacterEllipsis; t.FontFamily = UiFont;
            m.Header = t;
            m.Click += delegate { try { action(); } catch (Exception ex) { Log.Write(ex); } };
            return m;
        }
    }

    public static class Shell
    {
        public static bool IsApp(string p) { return p.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase); }

        public static void Open(string path)
        {
            try
            {
                if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) Process.Start("explorer.exe", "\"" + path + "\"");
                else
                {
                    ProcessStartInfo i = new ProcessStartInfo(path);
                    i.UseShellExecute = true;
                    Process.Start(i);
                }
            }
            catch (Exception ex)
            {
                Log.Write(ex);
                MessageBox.Show("Açılamadı: " + path + "\n" + ex.Message, App.Brand);
            }
        }

        public static object Call(object o, string name, System.Reflection.BindingFlags kind, params object[] args)
        {
            return o.GetType().InvokeMember(name, kind, null, o, args);
        }

        static readonly Dictionary<string, string> targets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Sabitlenen ogenin calisan pencerelerle eslestirilecegi anahtar.
        public static string Key(string path)
        {
            if (IsApp(path)) return path.Substring("shell:AppsFolder\\".Length).ToLowerInvariant();
            string t;
            if (targets.TryGetValue(path, out t)) return t;
            t = path;
            if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    object sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    object link = Call(sh, "CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, path);
                    string target = Call(link, "TargetPath", System.Reflection.BindingFlags.GetProperty) as string;
                    if (!string.IsNullOrEmpty(target)) t = target;
                }
                catch (Exception ex) { Log.Write(ex); }
            }
            t = t.ToLowerInvariant();
            targets[path] = t;
            return t;
        }

        public static string NameOf(string path)
        {
            if (IsApp(path))
            {
                foreach (KeyValuePair<string, string> a in Apps())
                    if (string.Equals(a.Value, path, StringComparison.OrdinalIgnoreCase)) return a.Key;
                return "Uygulama";
            }
            if (path.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)) return "Dosya Gezgini";
            string n = IOPath.GetFileNameWithoutExtension(path);
            return string.IsNullOrEmpty(n) ? path : n;
        }

        static List<KeyValuePair<string, string>> apps;

        // Baslat menusu kisayollari + Magaza uygulamalari (ad, yol).
        public static List<KeyValuePair<string, string>> Apps()
        {
            if (apps != null) return apps;
            SortedDictionary<string, string> found = new SortedDictionary<string, string>(StringComparer.CurrentCultureIgnoreCase);
            Environment.SpecialFolder[] roots = { Environment.SpecialFolder.CommonStartMenu, Environment.SpecialFolder.StartMenu };
            foreach (Environment.SpecialFolder r in roots) Scan(Environment.GetFolderPath(r), found);
            try
            {
                System.Reflection.BindingFlags call = System.Reflection.BindingFlags.InvokeMethod;
                System.Reflection.BindingFlags get = System.Reflection.BindingFlags.GetProperty;
                object sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                object folder = Call(sh, "NameSpace", call, "shell:AppsFolder");
                object items = Call(folder, "Items", call);
                int count = (int)Call(items, "Count", get);
                for (int i = 0; i < count; i++)
                {
                    object item = Call(items, "Item", call, i);
                    string name = (string)Call(item, "Name", get);
                    string id = (string)Call(item, "Path", get);
                    if (id.Contains("!") && !found.ContainsKey(name)) found[name] = "shell:AppsFolder\\" + id;
                }
            }
            catch (Exception ex) { Log.Write(ex); }
            apps = new List<KeyValuePair<string, string>>(found);
            return apps;
        }

        static void Scan(string dir, IDictionary<string, string> found)
        {
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*.lnk")) found[IOPath.GetFileNameWithoutExtension(f)] = f;
                foreach (string d in Directory.GetDirectories(dir)) Scan(d, found);
            }
            catch (Exception ex) { Log.Write(ex); }
        }
    }
}
