using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace NotchDock
{
    // Cam, neon, sivi efektleri ve logo.
    public static class Fx
    {
        public static readonly Color Cyan = Color.FromRgb(34, 228, 255);
        public static readonly Color Pink = Color.FromRgb(255, 79, 216);

        public static Color A(Color c, double alpha)
        {
            c.A = (byte)(Math.Max(0, Math.Min(1, alpha)) * 255);
            return c;
        }

        public static Brush Neon(double alpha)
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0, 0); b.EndPoint = new Point(1, 1);
            b.GradientStops.Add(new GradientStop(A(Cyan, alpha), 0));
            b.GradientStops.Add(new GradientStop(A(Theme.Parse(App.Settings.Accent), alpha), 0.5));
            b.GradientStops.Add(new GradientStop(A(Pink, alpha), 1));
            b.Freeze();
            return b;
        }

        public static Brush Glass(Color tint, double opacity)
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0, 0); b.EndPoint = new Point(0, 1);
            Color top = Color.FromRgb((byte)Math.Min(255, tint.R + 30), (byte)Math.Min(255, tint.G + 30), (byte)Math.Min(255, tint.B + 36));
            b.GradientStops.Add(new GradientStop(A(top, opacity), 0));
            b.GradientStops.Add(new GradientStop(A(tint, opacity * 0.85), 0.5));
            b.GradientStops.Add(new GradientStop(A(tint, opacity), 1));
            b.Freeze();
            return b;
        }

        public static DropShadowEffect Glow(Color c, double blur, double opacity)
        {
            DropShadowEffect e = new DropShadowEffect();
            e.Color = c; e.BlurRadius = blur; e.ShadowDepth = 0; e.Opacity = opacity;
            return e;
        }

        // Ust kenardaki cam parlamasi.
        public static Border Sheen(double radius)
        {
            Border b = new Border();
            b.CornerRadius = new CornerRadius(radius);
            b.BorderThickness = new Thickness(1);
            LinearGradientBrush g = new LinearGradientBrush(Color.FromArgb(120, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), 90);
            b.BorderBrush = g;
            b.IsHitTestVisible = false;
            return b;
        }

        // Yuvarlak kose kirpmasi.
        public static void Round(FrameworkElement e, double radius)
        {
            e.SizeChanged += delegate { e.Clip = new RectangleGeometry(new Rect(0, 0, e.ActualWidth, e.ActualHeight), radius, radius); };
        }

        // Yavasca suzulen renkli isik kureleri.
        public static Grid Liquid(double radius, double strength)
        {
            Grid g = new Grid();
            g.IsHitTestVisible = false;
            Color[] colors = { Cyan, Theme.Parse(App.Settings.Accent), Pink };
            HorizontalAlignment[] sides = { HorizontalAlignment.Left, HorizontalAlignment.Center, HorizontalAlignment.Right };
            for (int i = 0; i < 3; i++)
            {
                Ellipse e = new Ellipse();
                e.Width = 230; e.Height = 150;
                e.Fill = new RadialGradientBrush(A(colors[i], strength), A(colors[i], 0));
                e.HorizontalAlignment = sides[i];
                e.VerticalAlignment = VerticalAlignment.Center;
                e.Margin = new Thickness(-40, -60, -40, -60);
                if (App.Settings.Liquid)
                {
                    TranslateTransform t = new TranslateTransform();
                    e.RenderTransform = t;
                    Drift(t, TranslateTransform.XProperty, -70 + i * 10, 80 - i * 15, 5 + i * 1.7);
                    Drift(t, TranslateTransform.YProperty, 24 - i * 8, -28 + i * 6, 3.6 + i);
                }
                g.Children.Add(e);
            }
            Round(g, radius);
            return g;
        }

        static void Drift(TranslateTransform t, DependencyProperty p, double from, double to, double seconds)
        {
            DoubleAnimation a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds));
            a.AutoReverse = true;
            a.RepeatBehavior = RepeatBehavior.Forever;
            a.EasingFunction = Ease(EasingMode.EaseInOut);
            Timeline.SetDesiredFrameRate(a, 24);
            t.BeginAnimation(p, a);
        }

        public static IEasingFunction Ease(EasingMode mode)
        {
            if (mode == EasingMode.EaseOut)
            {
                SpringEase spring = new SpringEase();
                spring.EasingMode = EasingMode.EaseIn;
                return spring;
            }
            SineEase sine = new SineEase();
            sine.EasingMode = mode;
            return sine;
        }

        public static DoubleAnimation To(double to, int ms)
        {
            DoubleAnimation a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms * 1.25));
            a.EasingFunction = Ease(EasingMode.EaseOut);
            return a;
        }

        // Yumusak belirme: saydamlik + hafif kayma.
        public static void Appear(FrameworkElement e, double fromY, int ms, int delay)
        {
            TranslateTransform t = new TranslateTransform(0, fromY);
            e.RenderTransform = t;
            e.Opacity = 0;
            DoubleAnimation o = To(1, ms);
            DoubleAnimation y = To(0, ms);
            o.BeginTime = y.BeginTime = TimeSpan.FromMilliseconds(delay);
            e.BeginAnimation(UIElement.OpacityProperty, o);
            t.BeginAnimation(TranslateTransform.YProperty, y);
        }

        // Burxk logosu: ana damla ve ondan kopan kucuk damla (ozgun tasarim).
        public static FrameworkElement Logo(double size)
        {
            Canvas c = new Canvas();
            c.Width = c.Height = 100;
            LinearGradientBrush fill = new LinearGradientBrush();
            fill.MappingMode = BrushMappingMode.Absolute;
            fill.StartPoint = new Point(8, 90); fill.EndPoint = new Point(92, 10);
            fill.GradientStops.Add(new GradientStop(Cyan, 0));
            fill.GradientStops.Add(new GradientStop(Color.FromRgb(124, 92, 255), 0.55));
            fill.GradientStops.Add(new GradientStop(Pink, 1));
            Path p = new Path();
            p.Fill = fill;
            p.Data = Geometry.Parse("F1 M 42,26 C 50,26 55,30 60,28 C 66,25 64,8 79,8 C 90,8 94,17 92,25 C 89,37 76,34 72,40 C 69,45 76,50 76,60 C 76,79 61,94 42,94 C 23,94 8,79 8,60 C 8,41 23,26 42,26 Z");
            c.Children.Add(p);
            Ellipse shine = new Ellipse();
            shine.Width = 30; shine.Height = 18;
            shine.Fill = new SolidColorBrush(Color.FromArgb(130, 255, 255, 255));
            shine.RenderTransform = new RotateTransform(-30, 15, 9);
            Canvas.SetLeft(shine, 18); Canvas.SetTop(shine, 40);
            c.Children.Add(shine);
            Viewbox v = new Viewbox();
            v.Width = v.Height = size;
            v.Child = c;
            v.Effect = Glow(Color.FromRgb(124, 92, 255), size * 0.3, 0.9);
            return v;
        }
    }
}
