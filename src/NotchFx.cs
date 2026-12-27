using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace NotchDock
{
    // Notch'tan kopan uc efekt: erime damlasi, ates bocekleri, ikiz kure.
    public class NotchFx : Canvas
    {
        const double Floor = 250;               // damlanin carptigi yukseklik
        static readonly Color Body = Color.FromRgb(5, 6, 12);

        class Spark
        {
            public Ellipse View;
            public double X, Y, VX, VY, Age, Life, Phase;
        }

        readonly FrameworkElement shape;        // notch govdesi
        readonly double center;
        readonly Random random = new Random();

        // 1) erime
        readonly Path dripNeck = new Path();
        readonly Ellipse drip = new Ellipse();
        double dripAge = -1, dripY, dripSpeed, dripX;
        readonly List<Spark> splash = new List<Spark>();
        readonly List<Spark> rings = new List<Spark>();

        // 2) ates bocekleri
        readonly List<Spark> swarm = new List<Spark>();

        // 3) ikiz kure
        readonly Path twinNeck = new Path();
        readonly Grid twin = new Grid();
        readonly Path arc = new Path();
        readonly TextBlock twinText = Theme.Label("", 11, Brushes.White);
        double split, splitSpeed;
        bool twinWanted;
        public Action TwinClick;

        bool running;
        TimeSpan last;

        public NotchFx(FrameworkElement shape, double windowWidth)
        {
            this.shape = shape;
            center = windowWidth / 2;

            dripNeck.Fill = drip.Fill = Theme.Brush(Body);
            drip.Stroke = Fx.Neon(1); drip.StrokeThickness = 1.4;
            dripNeck.IsHitTestVisible = drip.IsHitTestVisible = false;
            Children.Add(dripNeck); Children.Add(drip);

            twinNeck.Fill = Theme.Brush(Body);
            twinNeck.IsHitTestVisible = false;
            twin.Width = twin.Height = 30;
            Ellipse back = new Ellipse();
            back.Fill = Theme.Brush(Body);
            back.Stroke = Theme.Brush("#33FFFFFF"); back.StrokeThickness = 2;
            twin.Children.Add(back);
            arc.StrokeThickness = 2;
            arc.StrokeStartLineCap = arc.StrokeEndLineCap = PenLineCap.Round;
            twin.Children.Add(arc);
            twinText.HorizontalAlignment = HorizontalAlignment.Center;
            twin.Children.Add(twinText);
            twin.Cursor = Cursors.Hand;
            twin.MouseLeftButtonUp += delegate { if (TwinClick != null) TwinClick(); };
            Children.Add(twinNeck); Children.Add(twin);

            drip.Visibility = dripNeck.Visibility = twin.Visibility = twinNeck.Visibility = Visibility.Hidden;
        }

        double Bottom { get { return shape.ActualHeight; } }

        // ---------- tetikleyiciler ----------
        public void Drip()
        {
            if (!App.Settings.FxDrip || dripAge >= 0) return;
            dripAge = 0; dripSpeed = 0;
            dripX = center + (random.NextDouble() - 0.5) * shape.ActualWidth * 0.5;
            Wake();
        }

        public void Swarm(int count)
        {
            if (!App.Settings.FxSwarm || swarm.Count > 0) return;
            for (int i = 0; i < count; i++)
            {
                Spark s = Dot(i % 3 == 0 ? Fx.Pink : i % 3 == 1 ? Fx.Cyan : Theme.Parse(App.Settings.Accent), 7 + random.NextDouble() * 7);
                s.X = center + (random.NextDouble() - 0.5) * shape.ActualWidth * 0.8;
                s.Y = Bottom - 4;
                double angle = Math.PI * (0.08 + 0.84 * random.NextDouble());
                double force = 110 + random.NextDouble() * 210;
                s.VX = Math.Cos(angle) * force; s.VY = Math.Sin(angle) * force;
                s.Life = 1.3 + random.NextDouble() * 0.7;
                s.Phase = random.NextDouble() * 6.28;
                swarm.Add(s);
            }
            Wake();
        }

        // Ikiz kure: metin ve kalan oran (0..1). null verilirse govdeye geri katilir.
        public void Twin(string text, double fraction, Brush color, bool icon)
        {
            twinWanted = text != null && App.Settings.FxTwin;
            if (twinWanted)
            {
                twinText.Text = text;
                twinText.FontFamily = icon ? Theme.IconFont : Theme.UiFont;
                arc.Stroke = color;
                arc.Data = Arc(15, 15, 14, Math.Max(0.001, Math.Min(0.999, fraction)));
            }
            if (twinWanted || split > 0) Wake();
        }

        // Tam ekrana gecince her sey aninda toplanir.
        public void Reset()
        {
            dripAge = -1; split = splitSpeed = 0; twinWanted = false;
            Clear(splash); Clear(rings); Clear(swarm);
            drip.Visibility = dripNeck.Visibility = twin.Visibility = twinNeck.Visibility = Visibility.Hidden;
            Sleep();
        }

        // ---------- dongu ----------
        void Wake()
        {
            if (running) return;
            running = true;
            last = TimeSpan.Zero;
            CompositionTarget.Rendering += Frame;
        }

        void Sleep()
        {
            if (!running) return;
            running = false;
            CompositionTarget.Rendering -= Frame;
        }

        void Frame(object o, EventArgs e)
        {
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            if (now == last) return;
            double dt = last == TimeSpan.Zero ? 1.0 / 60 : Math.Min(0.033, (now - last).TotalSeconds);
            last = now;
            StepDrip(dt);
            StepSplash(dt);
            StepSwarm(dt);
            bool twinMoving = StepTwin(dt);
            if (dripAge < 0 && splash.Count == 0 && rings.Count == 0 && swarm.Count == 0 && !twinMoving) Sleep();
        }

        // 1) Alt kenarda birikir, boynu incelir, kopar, duser, sicrar.
        void StepDrip(double dt)
        {
            if (dripAge < 0) return;
            dripAge += dt;
            const double gather = 1.1;
            double b = Bottom, w, h;
            if (dripAge < gather)
            {
                double k = dripAge / gather, ease = k * k;
                w = 8 + 10 * k;
                h = w * (1 + 0.35 * ease);
                dripY = b - 7 + 30 * ease;
                double half = Math.Max(0.8, 9 * (1 - ease)), top = b - 2, low = dripY + 3;
                StreamGeometry g = new StreamGeometry();
                using (StreamGeometryContext c = g.Open())
                {
                    c.BeginFigure(new Point(dripX - 18, top), true, true);
                    c.QuadraticBezierTo(new Point(dripX - half, top + 1), new Point(dripX - half, (top + low) / 2), false, true);
                    c.QuadraticBezierTo(new Point(dripX - half, low), new Point(dripX, low), false, true);
                    c.QuadraticBezierTo(new Point(dripX + half, low), new Point(dripX + half, (top + low) / 2), false, true);
                    c.QuadraticBezierTo(new Point(dripX + half, top + 1), new Point(dripX + 18, top), false, true);
                }
                dripNeck.Data = g;
                dripNeck.Visibility = Visibility.Visible;
            }
            else
            {
                dripNeck.Visibility = Visibility.Hidden;
                dripSpeed += 900 * dt;
                dripY += dripSpeed * dt;
                double stretch = 1 + Math.Min(0.8, dripSpeed / 800);
                w = 17 / Math.Sqrt(stretch); h = 17 * stretch;
                if (dripY >= Floor)
                {
                    dripAge = -1;
                    drip.Visibility = Visibility.Hidden;
                    Splash(dripX, Floor);
                    return;
                }
            }
            drip.Width = w; drip.Height = h;
            SetLeft(drip, dripX - w / 2); SetTop(drip, dripY - h / 2);
            drip.Visibility = Visibility.Visible;
        }

        void Splash(double x, double y)
        {
            for (int i = 0; i < 12; i++)
            {
                Spark s = Dot(i % 2 == 0 ? Fx.Cyan : Fx.Pink, 5 + random.NextDouble() * 5);
                s.X = x; s.Y = y;
                s.VX = (random.NextDouble() - 0.5) * 260;
                s.VY = -90 - random.NextDouble() * 170;
                s.Life = 0.45 + random.NextDouble() * 0.3;
                splash.Add(s);
            }
            for (int i = 0; i < 3; i++)
            {
                Spark ring = new Spark();
                ring.View = new Ellipse();
                ring.View.Stroke = Fx.Neon(1);
                ring.View.StrokeThickness = 1.6;
                ring.View.IsHitTestVisible = false;
                ring.View.Opacity = 0;
                ring.X = x; ring.Y = y; ring.Age = -i * 0.14; ring.Life = 0.8;
                Children.Add(ring.View);
                rings.Add(ring);
            }
        }

        void StepSplash(double dt)
        {
            for (int i = splash.Count - 1; i >= 0; i--)
            {
                Spark s = splash[i];
                s.Age += dt;
                s.VY += 900 * dt;
                s.X += s.VX * dt; s.Y += s.VY * dt;
                if (s.Age >= s.Life) { Remove(splash, i); continue; }
                Place(s, 1 - s.Age / s.Life);
            }
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                Spark r = rings[i];
                r.Age += dt;
                if (r.Age >= r.Life) { Remove(rings, i); continue; }
                if (r.Age < 0) continue;
                double k = r.Age / r.Life, w = 10 + 110 * Math.Sqrt(k);
                r.View.Width = w; r.View.Height = w * 0.26;
                r.View.Opacity = 1 - k;
                SetLeft(r.View, r.X - w / 2); SetTop(r.View, r.Y - w * 0.13);
            }
        }

        // 2) Sacilir, salinir, sonra notch tarafindan geri emilir.
        void StepSwarm(double dt)
        {
            for (int i = swarm.Count - 1; i >= 0; i--)
            {
                Spark s = swarm[i];
                s.Age += dt;
                double back = s.Age - s.Life;
                if (back < 0)
                {
                    s.VX += Math.Cos(s.Phase + s.Age * 7) * 320 * dt;
                    s.VY += Math.Sin(s.Phase + s.Age * 5) * 320 * dt;
                    double drag = Math.Pow(0.12, dt);
                    s.VX *= drag; s.VY *= drag;
                }
                else
                {
                    double dx = center - s.X, dy = Bottom / 2 - s.Y;
                    double pull = 9 + back * 22;
                    s.VX += (dx * pull - s.VX * 5) * dt;
                    s.VY += (dy * pull - s.VY * 5) * dt;
                }
                s.X += s.VX * dt; s.Y += s.VY * dt;
                bool absorbed = back > 0 && s.Y < Bottom && Math.Abs(s.X - center) < shape.ActualWidth / 2;
                if (absorbed || back > 2) { Remove(swarm, i); continue; }
                Place(s, 0.65 + 0.35 * Math.Sin(s.Phase + s.Age * 12));
            }
        }

        // 3) Sol kenardan yayli sekilde ayrilir; is bitince geri birlesir.
        bool StepTwin(double dt)
        {
            double target = twinWanted ? 1 : 0;
            splitSpeed += ((target - split) * 70 - splitSpeed * 11.5) * dt;
            split += splitSpeed * dt;
            if (target == 0 && split < 0.01 && Math.Abs(splitSpeed) < 0.05)
            {
                split = splitSpeed = 0;
                twin.Visibility = twinNeck.Visibility = Visibility.Hidden;
                return false;
            }
            double edge = center - shape.ActualWidth / 2;
            double left = edge + 4 - Math.Max(0, split) * 44;
            SetLeft(twin, left); SetTop(twin, 1);
            twin.Visibility = Visibility.Visible;
            double gap = edge - (left + 30);
            if (gap < 10 && gap > -30)
            {
                double half = 13 * Math.Max(0.08, Math.Min(1, 1 - gap / 10));
                double a = left + 16, b = edge + 10, mid = (edge + left + 30) / 2;
                StreamGeometry g = new StreamGeometry();
                using (StreamGeometryContext c = g.Open())
                {
                    c.BeginFigure(new Point(a, 2), true, true);
                    c.QuadraticBezierTo(new Point(mid, 16 - half * 0.9), new Point(b, 2), false, true);
                    c.LineTo(new Point(b, 30), false, true);
                    c.QuadraticBezierTo(new Point(mid, 16 + half * 0.9), new Point(a, 30), false, true);
                }
                twinNeck.Data = g;
                twinNeck.Visibility = Visibility.Visible;
            }
            else twinNeck.Visibility = Visibility.Hidden;
            // Yerine oturunca dongu durabilir.
            return !(target == 1 && Math.Abs(1 - split) < 0.002 && Math.Abs(splitSpeed) < 0.02);
        }

        // ---------- yardimcilar ----------
        Spark Dot(Color c, double size)
        {
            Spark s = new Spark();
            s.View = new Ellipse();
            s.View.Width = s.View.Height = size * 1.8;
            RadialGradientBrush fill = new RadialGradientBrush();
            fill.GradientStops.Add(new GradientStop(Colors.White, 0));
            fill.GradientStops.Add(new GradientStop(c, 0.35));
            fill.GradientStops.Add(new GradientStop(Fx.A(c, 0), 1));
            fill.Freeze();
            s.View.Fill = fill;
            s.View.IsHitTestVisible = false;
            s.View.Opacity = 0;
            Children.Add(s.View);
            return s;
        }

        static void Place(Spark s, double opacity)
        {
            s.View.Opacity = Math.Max(0, Math.Min(1, opacity));
            SetLeft(s.View, s.X - s.View.Width / 2); SetTop(s.View, s.Y - s.View.Height / 2);
        }

        void Remove(List<Spark> list, int i)
        {
            Children.Remove(list[i].View);
            list.RemoveAt(i);
        }

        void Clear(List<Spark> list)
        {
            for (int i = list.Count - 1; i >= 0; i--) Remove(list, i);
        }

        static Geometry Arc(double cx, double cy, double r, double fraction)
        {
            double a = fraction * Math.PI * 2;
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(new Point(cx, cy - r), false, false);
                c.ArcTo(new Point(cx + r * Math.Sin(a), cy - r * Math.Cos(a)), new Size(r, r), 0, fraction > 0.5, SweepDirection.Clockwise, true, false);
            }
            g.Freeze();
            return g;
        }
    }
}
