using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using SD = System.Drawing;

namespace NotchDock
{
    // Kritik sonumlu yay egrisi: yumusak kalkis, yumusak durus. EasingMode.EaseIn ile kullanilir.
    public class SpringEase : EasingFunctionBase
    {
        protected override double EaseInCore(double t)
        {
            const double w = 8.5;
            return (1 - (1 + w * t) * Math.Exp(-w * t)) / (1 - (1 + w) * Math.Exp(-w));
        }

        protected override Freezable CreateInstanceCore() { return new SpringEase(); }
    }

    public static class Glassy
    {
        // Verilen ekran alaninin (WPF birimi) kucultulmus goruntusunu alir; bulaniklastirilip cam arkasi yapilir.
        public static ImageSource Capture(Rect area)
        {
            IntPtr h = IntPtr.Zero;
            try
            {
                double scale = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth;
                int x = (int)(area.X * scale), y = (int)(area.Y * scale);
                int w = Math.Max(8, (int)(area.Width * scale)), ht = Math.Max(8, (int)(area.Height * scale));
                using (SD.Bitmap full = new SD.Bitmap(w, ht))
                {
                    using (SD.Graphics g = SD.Graphics.FromImage(full))
                        g.CopyFromScreen(x, y, 0, 0, new SD.Size(w, ht));
                    using (SD.Bitmap small = new SD.Bitmap(Math.Max(2, w / 6), Math.Max(2, ht / 6)))
                    {
                        using (SD.Graphics g = SD.Graphics.FromImage(small))
                        {
                            g.InterpolationMode = SD.Drawing2D.InterpolationMode.HighQualityBilinear;
                            g.DrawImage(full, 0, 0, small.Width, small.Height);
                        }
                        h = small.GetHbitmap();
                        BitmapSource result = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        result.Freeze();
                        return result;
                    }
                }
            }
            catch (Exception ex) { Log.Write(ex); return null; }
            finally { if (h != IntPtr.Zero) Native.DeleteObject(h); }
        }

        public static Image Backdrop(double blurRadius)
        {
            Image img = new Image();
            img.Stretch = Stretch.UniformToFill;
            img.Margin = new Thickness(-24);
            BlurEffect blur = new BlurEffect();
            blur.Radius = blurRadius;
            img.Effect = blur;
            img.CacheMode = new BitmapCache(0.5);
            img.IsHitTestVisible = false;
            return img;
        }

        // Bulaniklik efekti yerine kademeli cizgilerle neon hale (her karede yeniden bulaniklastirma yok).
        public static Grid Halo(CornerRadius radius, double strength)
        {
            Grid g = new Grid();
            g.IsHitTestVisible = false;
            double[] alpha = { 0.42, 0.20, 0.11, 0.06, 0.03 };
            for (int i = 0; i < alpha.Length; i++)
            {
                double out_ = 1 + i * 2;
                Border b = new Border();
                b.BorderThickness = new Thickness(2);
                b.BorderBrush = Fx.Neon(alpha[i] * strength);
                b.Margin = new Thickness(-out_, radius.TopLeft == 0 ? 0 : -out_, -out_, -out_);
                b.CornerRadius = new CornerRadius(radius.TopLeft == 0 ? 0 : radius.TopLeft + out_, radius.TopRight == 0 ? 0 : radius.TopRight + out_,
                    radius.BottomRight + out_, radius.BottomLeft + out_);
                g.Children.Add(b);
            }
            return g;
        }

        // Capraz cam yansimasi.
        public static Border Streak()
        {
            Border b = new Border();
            LinearGradientBrush br = new LinearGradientBrush();
            br.StartPoint = new Point(0, 0); br.EndPoint = new Point(1, 1);
            br.GradientStops.Add(new GradientStop(Color.FromArgb(46, 255, 255, 255), 0));
            br.GradientStops.Add(new GradientStop(Color.FromArgb(12, 255, 255, 255), 0.32));
            br.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.33));
            br.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.7));
            br.GradientStops.Add(new GradientStop(Color.FromArgb(20, 255, 255, 255), 1));
            b.Background = br;
            b.IsHitTestVisible = false;
            return b;
        }

        // Yalnizca alt koseleri yuvarlak kirpma (notch).
        public static void RoundBottom(FrameworkElement e, double radius)
        {
            e.SizeChanged += delegate
            {
                e.Clip = new RectangleGeometry(new Rect(0, -radius, e.ActualWidth, e.ActualHeight + radius), radius, radius);
            };
        }
    }
}
