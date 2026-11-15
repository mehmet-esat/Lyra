using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Lyra
{
    /// <summary>
    /// Ekranın kenarında parlayan sabit beyaz bir çerçeve ve bu çerçeve boyunca sabit hızla,
    /// hep saat yönünde dönen parlak bir ışık: parlayan bir yıldız başı, uzun sönen bir kuyruk,
    /// etrafa yayılan ışık ve arkasında dağılan ışık tozları. Müziğe tepki vermez; sadece ilerler.
    /// </summary>
    public class FrameRunner
    {
        private const double LapSeconds = 8.0;   // bir tur süresi
        private const double Inset = 5;           // kenardan içeri
        private const double Radius = 16;         // köşe yuvarlaklığı

        private static readonly Geometry Sparkle = Geometry.Parse(
            "M0,-16 C1.2,-3.2 3.2,-1.2 16,0 C3.2,1.2 1.2,3.2 0,16 C-1.2,3.2 -3.2,1.2 -16,0 C-3.2,-1.2 -1.2,-3.2 0,-16 Z");

        private class Layer { public Path Path; public double Length; public double Thickness; public double BaseOpacity; public bool Breathe; }
        private class Dust { public Ellipse E; public double Born, Life, Vx, Vy, X, Y; }

        private readonly Canvas _c;
        private readonly List<Layer> _layers = new List<Layer>();
        private readonly List<Dust> _dust = new List<Dust>();
        private readonly List<Path> _rim = new List<Path>();
        private readonly Path _star;
        private readonly Ellipse _flare;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Random _rnd = new Random();
        private Rect _rect;
        private double _perimeter, _lastDust;

        public FrameRunner(Canvas canvas)
        {
            _c = canvas;
            // Sabit çerçeve: ekranın kenarında parlayan beyaz bir ışık (içeri yayılan pus + parıltı + parlak çizgi).
            // Hareket etmediği için bir kez çizilip önbellekte tutulur.
            Rim(60, 0.12, 40);
            Rim(22, 0.40, 14);
            Rim(9, 0.75, 5);
            Rim(2.5, 1.0, 0);

            // Ekranın içine yayılan geniş, yumuşak ışık
            Add(520, 70, 0.12, blur: 50, breathe: true);
            // Şeridin etrafındaki hale
            Add(380, 20, 0.45, blur: 16, breathe: true);
            // Kuyruk: başı aynı noktada, farklı uzunlukta üst üste binen katmanlar → pürüzsüz sönme
            for (int i = 0; i < 16; i++) Add(60 + i * 45, 3, 0.13);
            // Baş: parlak çekirdek
            Add(140, 5, 0.9, blur: 3);
            Add(55, 8, 1.0, blur: 5);

            // Başta parlayan ışık topu ve yıldız
            _flare = new Ellipse
            {
                Width = 90, Height = 90, IsHitTestVisible = false,
                Fill = new RadialGradientBrush(Color.FromArgb(200, 255, 255, 255), Color.FromArgb(0, 255, 255, 255))
            };
            _star = new Path
            {
                Data = Sparkle, Fill = Brushes.White, IsHitTestVisible = false,
                Effect = new DropShadowEffect { Color = Colors.White, BlurRadius = 24, ShadowDepth = 0, Opacity = 1 },
                RenderTransform = new ScaleTransform(1, 1)
            };
            _c.Children.Add(_flare);
            _c.Children.Add(_star);

            _c.SizeChanged += (s, e) => Layout();
        }

        private void Rim(double thickness, double opacity, double blur)
        {
            var p = new Path { Stroke = Brushes.White, StrokeThickness = thickness, Opacity = opacity, IsHitTestVisible = false, CacheMode = new BitmapCache() };
            if (blur > 0) p.Effect = new BlurEffect { Radius = blur };
            _rim.Add(p);
            _c.Children.Add(p);
        }

        private void Add(double length, double thickness, double opacity, double blur = 0, bool breathe = false)
        {
            var p = new Path
            {
                Stroke = Brushes.White,
                StrokeThickness = thickness,
                Opacity = opacity,
                StrokeDashCap = PenLineCap.Round,
                IsHitTestVisible = false
            };
            if (blur > 0) p.Effect = new BlurEffect { Radius = blur };
            _layers.Add(new Layer { Path = p, Length = length, Thickness = thickness, BaseOpacity = opacity, Breathe = breathe });
            _c.Children.Add(p);
        }

        private void Layout()
        {
            double w = _c.ActualWidth, h = _c.ActualHeight;
            if (w < 50 || h < 50) return;
            _rect = new Rect(Inset, Inset, w - 2 * Inset, h - 2 * Inset);
            var geo = new RectangleGeometry(_rect, Radius, Radius);
            geo.Freeze();
            foreach (var r in _rim) r.Data = geo;
            foreach (var l in _layers) l.Path.Data = geo;
            _perimeter = 2 * (_rect.Width - 2 * Radius) + 2 * (_rect.Height - 2 * Radius) + 2 * Math.PI * Radius;
            foreach (var l in _layers)
                // Kesik çizgi deseni kalınlık biriminde: [şerit, kalan boşluk]
                l.Path.StrokeDashArray = new DoubleCollection { l.Length / l.Thickness, Math.Max(1, _perimeter - l.Length) / l.Thickness };
        }

        /// <summary>Çerçeve üzerindeki s uzaklığındaki nokta ve gidiş yönü (yol üst kenarda sol+r'den başlar, saat yönü).</summary>
        private (Point p, Vector dir) PointAt(double s)
        {
            double L = _rect.Left, T = _rect.Top, R = _rect.Right, B = _rect.Bottom, r = Radius;
            double top = _rect.Width - 2 * r, side = _rect.Height - 2 * r, arc = Math.PI * r / 2;
            s %= _perimeter; if (s < 0) s += _perimeter;
            if (s < top) return (new Point(L + r + s, T), new Vector(1, 0)); s -= top;
            if (s < arc) return Arc(R - r, T + r, -90 + s / arc * 90); s -= arc;
            if (s < side) return (new Point(R, T + r + s), new Vector(0, 1)); s -= side;
            if (s < arc) return Arc(R - r, B - r, 0 + s / arc * 90); s -= arc;
            if (s < top) return (new Point(R - r - s, B), new Vector(-1, 0)); s -= top;
            if (s < arc) return Arc(L + r, B - r, 90 + s / arc * 90); s -= arc;
            if (s < side) return (new Point(L, B - r - s), new Vector(0, -1)); s -= side;
            return Arc(L + r, T + r, 180 + Math.Min(1, s / arc) * 90);
        }

        private static (Point, Vector) Arc(double cx, double cy, double deg)
        {
            var a = deg * Math.PI / 180;
            return (new Point(cx + Math.Cos(a) * Radius, cy + Math.Sin(a) * Radius), new Vector(-Math.Sin(a), Math.Cos(a)));
        }

        /// <summary>Her karede çağrılır; sadece zamana göre ilerler.</summary>
        public void Tick()
        {
            if (_perimeter <= 0) { Layout(); if (_perimeter <= 0) return; }
            var t = _clock.Elapsed.TotalSeconds;
            var head = (t / LapSeconds % 1.0) * _perimeter;
            var breathe = 0.85 + 0.15 * Math.Sin(t * 2.4); // hafif nefes alma (zamana bağlı, müziğe değil)
            foreach (var l in _layers)
            {
                l.Path.StrokeDashOffset = (l.Length - head) / l.Thickness;
                if (l.Breathe) l.Path.Opacity = l.BaseOpacity * breathe;
            }

            // WPF'in yuvarlak dikdörtgeni sol üst köşe yayının başından başlar; bir yay kadar geri al
            var (p, dir) = PointAt(head - Math.PI * Radius / 2);
            Canvas.SetLeft(_flare, p.X - 45); Canvas.SetTop(_flare, p.Y - 45);
            _flare.Opacity = 0.75 * breathe;
            Canvas.SetLeft(_star, p.X); Canvas.SetTop(_star, p.Y);
            var sc = (ScaleTransform)_star.RenderTransform;
            sc.ScaleX = sc.ScaleY = 0.85 + 0.2 * Math.Sin(t * 7.0);

            // Arkasında dağılan ışık tozları
            if (t - _lastDust > 0.035)
            {
                _lastDust = t;
                var normal = new Vector(dir.Y, -dir.X); // dışa doğru
                var spread = (_rnd.NextDouble() - 0.5) * 2;
                var d = new Dust
                {
                    E = new Ellipse { Width = 3, Height = 3, Fill = Brushes.White, IsHitTestVisible = false },
                    Born = t,
                    Life = 0.7 + _rnd.NextDouble() * 0.9,
                    X = p.X, Y = p.Y,
                    Vx = -dir.X * (8 + _rnd.NextDouble() * 18) - normal.X * spread * 14,
                    Vy = -dir.Y * (8 + _rnd.NextDouble() * 18) - normal.Y * spread * 14
                };
                var size = 1.5 + _rnd.NextDouble() * 2.5;
                d.E.Width = d.E.Height = size;
                _c.Children.Add(d.E);
                _dust.Add(d);
            }
            for (int i = _dust.Count - 1; i >= 0; i--)
            {
                var d = _dust[i];
                var age = t - d.Born;
                if (age >= d.Life) { _c.Children.Remove(d.E); _dust.RemoveAt(i); continue; }
                var f = age / d.Life;
                Canvas.SetLeft(d.E, d.X + d.Vx * age - d.E.Width / 2);
                Canvas.SetTop(d.E, d.Y + d.Vy * age - d.E.Height / 2);
                d.E.Opacity = (1 - f) * (0.6 + 0.4 * Math.Sin(age * 25 + i)); // pırıltı
            }
        }
    }
}
