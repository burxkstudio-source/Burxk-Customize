using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using IOPath = System.IO.Path;

namespace NotchDock
{
    // "--selftest <klasor>": tum arayuzleri acip PNG olarak kaydeder. Sisteme dokunmaz; CI'da calisir.
    public static class SelfTest
    {
        static string dir;
        static int errors;
        public static bool Active;

        public static int Run(Application app, string folder)
        {
            dir = folder;
            Active = true;
            Directory.CreateDirectory(dir);
            app.DispatcherUnhandledException += delegate(object o, DispatcherUnhandledExceptionEventArgs e)
            {
                Note_("HATA " + e.Exception);
                errors++;
                e.Handled = true;
            };
            app.Startup += delegate
            {
                try { All(); }
                catch (Exception ex) { Note_("HATA " + ex); errors++; }
                app.Shutdown(errors == 0 ? 0 : 1);
            };
            return app.Run();
        }

        static void Note_(string s) { File.AppendAllText(IOPath.Combine(dir, "selftest.log"), s + Environment.NewLine); }

        static void Wait(int ms)
        {
            DispatcherFrame frame = new DispatcherFrame();
            DispatcherTimer t = new DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(ms);
            t.Tick += delegate { t.Stop(); frame.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(frame);
        }

        static void Shot(Window w, string name)
        {
            FrameworkElement root = w.Content as FrameworkElement;
            int width = (int)Math.Max(1, w.ActualWidth), height = (int)Math.Max(1, w.ActualHeight);
            DrawingVisual v = new DrawingVisual();
            using (DrawingContext dc = v.RenderOpen())
            {
                if (w.Background != null) dc.DrawRectangle(w.Background, null, new Rect(0, 0, width, height));
            }
            RenderTargetBitmap bmp = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(v);
            bmp.Render(root);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (FileStream fs = File.Create(IOPath.Combine(dir, name + ".png"))) enc.Save(fs);
            Note_("ok " + name + " " + width + "x" + height);
        }

        static void All()
        {
            Settings s = App.Settings;
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            s.Pinned.Clear();
            s.Pinned.Add(IOPath.Combine(win, "explorer.exe"));
            s.Pinned.Add(IOPath.Combine(win, @"System32\notepad.exe"));
            s.Pinned.Add(IOPath.Combine(win, @"System32\cmd.exe"));
            s.ReserveSpace = false;

            DockWindow dock = new DockWindow();
            dock.Show(); Wait(2000); Shot(dock, "dock"); dock.Close();

            NotchWindow notch = new NotchWindow();
            notch.Show(); Wait(1500); Shot(notch, "notch-kapali");
            notch.Expand(true); Wait(4000); Shot(notch, "notch-acik");
            notch.Expand(false); Wait(900);
            notch.PreviewDroplet(); Wait(1200); Shot(notch, "notch-damla");
            notch.Close();

            StartMenu start = new StartMenu();
            start.Show(); Wait(3000); Shot(start, "baslat"); start.Dismiss(); Wait(600);

            // Ornek bir bildirim veritabani verilirse okuyucu da sinanir.
            string db = Environment.GetEnvironmentVariable("BURXK_TEST_DB");
            if (!string.IsNullOrEmpty(db))
            {
                Notifications.Database = db;
                System.Collections.Generic.List<Note> read = Notifications.Read(0);
                Note_("bildirim okundu: " + read.Count);
                if (read.Count == 0) errors++;
                foreach (Note n in read) { n.App = "Deneme"; Notifications.History.Add(n); }
            }
            Note sample = new Note();
            sample.App = "Burxk"; sample.AppId = ""; sample.Title = "Kurulum tamam";
            sample.Body = "Bildirimler artık temana uygun görünüyor."; sample.Time = DateTime.Now;
            ToastWindow toast = new ToastWindow();
            toast.Push(sample); Wait(1500); Shot(toast, "bildirim"); toast.Close();
            Notifications.History.Insert(0, sample);
            NotificationPanel panel = new NotificationPanel();
            panel.Show(); Wait(1800); Shot(panel, "bildirim-paneli"); panel.Dismiss(); Wait(700);

            // Kilit ekrani komutu denenir; sunucu surumlerinde desteklenmeyebilir, sonuc yalnizca kaydedilir.
            string image = ThemePack.All[0].Image;
            if (File.Exists(image))
            {
                bool finished = false;
                LockScreen.Set(image, delegate(bool ok) { Note_("kilit ekrani: " + ok); finished = true; });
                for (int i = 0; i < 60 && !finished; i++) Wait(500);
            }

            SettingsWindow settings = new SettingsWindow();
            settings.Show();
            for (int i = 0; i < SettingsWindow.PageCount; i++)
            {
                settings.GoTo(i); Wait(1300); Shot(settings, "ayarlar-" + i);
            }
            settings.Close();
        }
    }
}
