using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Lyra
{
    /// <summary>
    /// "Yıldızlar" şarkı sözü stili: her söylenen kelime gerçek bir takımyıldızın sıradaki yıldızına dönüşür,
    /// çizgiler takımyıldızın gerçek çizgileri. Şekil tamamlanınca adı belirir; sonraki kelimede yavaşça söner
    /// ve ekranın başka bir yerinde yeni bir takımyıldız başlar. O an söylenen kelime büyük ve parlak yazılır.
    /// </summary>
    public class StarLyrics
    {
        private class Star
        {
            public Point P;
            public Path Shape;
            public TextBlock Label;
            public List<Line> Lines = new List<Line>();
            public double Phase, Speed;
            public double Born;
        }

        private static readonly Geometry Sparkle = Geometry.Parse(
            "M0,-11 C0.8,-2.2 2.2,-0.8 11,0 C2.2,0.8 0.8,2.2 0,11 C-0.8,2.2 -2.2,0.8 -11,0 C-2.2,-0.8 -0.8,-2.2 0,-11 Z");

        private const int MaxStars = 24;   // yaşa göre sönükleşme ölçeği
        private const int RandomMaxStars = 19; // rastgele modda ekranda kalan yıldız (24'ten %25 hızlı silinsin diye)

        private readonly Canvas _c;
        private readonly List<Star> _stars = new List<Star>();
        private readonly Random _rnd = new Random();
        private readonly Ellipse _ring;
        private TextBlock _big;
        // Şu anki takımyıldız
        private Constellation _con;
        private Point[] _pts;
        private int[] _order;
        private List<int>[] _adj;
        private Star[] _placed;
        private int _next;
        private TextBlock _name;
        private readonly List<Constellation> _recent = new List<Constellation>();

        /// <summary>Rastgele mod: takımyıldız yerine her kelime bir öncekinin yanına rastgele düşer (ilk sürüm).</summary>
        public bool RandomMode
        {
            get => _randomMode;
            set { if (_randomMode != value) { _randomMode = value; Reset(); } }
        }
        private bool _randomMode;
        private double _dir;
        private double _t;
        private int _lineIdx = -2, _wordIdx = -1;
        private string _key;

        public StarLyrics(Canvas canvas)
        {
            _c = canvas;
            _ring = new Ellipse
            {
                Width = 46, Height = 46, Stroke = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)),
                StrokeThickness = 1.4, Opacity = 0, IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1)
            };
            Panel.SetZIndex(_ring, 5);
            _c.Children.Add(_ring);
        }

        public void Reset()
        {
            foreach (var s in _stars) RemoveNow(s);
            _stars.Clear();
            if (_big != null) { _c.Children.Remove(_big); _big = null; }
            if (_name != null) { _c.Children.Remove(_name); _name = null; }
            _con = null;
            _ring.Opacity = 0;
            _lineIdx = -2; _wordIdx = -1;
        }

        public void Update(Lyrics l, string trackKey, TimeSpan pos, Color accent, double beat)
        {
            _t += 0.016;
            if (trackKey != _key) { _key = trackKey; Reset(); }
            Twinkle(beat);
            if (l == null || !l.Synced) return;

            var idx = l.IndexAt(pos);
            if (_lineIdx >= 0 && idx < _lineIdx) Reset(); // geri sarıldı
            if (idx < 0) return;

            var line = l.Lines[idx];
            var words = (line.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (idx != _lineIdx) { _lineIdx = idx; _wordIdx = -1; }
            if (words.Length == 0) return;

            // Satırın süresini kelimelere uzunluklarına göre dağıt
            var end = idx + 1 < l.Lines.Count ? l.Lines[idx + 1].Time : line.Time + TimeSpan.FromSeconds(4);
            var dur = Math.Max(0.4, Math.Min((end - line.Time).TotalSeconds, 9) * 0.88);
            double totalW = 0;
            foreach (var w in words) totalW += w.Length + 2;
            var el = (pos - line.Time).TotalSeconds;
            int wi = 0;
            double acc = 0;
            for (int i = 0; i < words.Length; i++)
            {
                if (el >= acc / totalW * dur) wi = i;
                acc += words[i].Length + 2;
            }
            while (_wordIdx < wi)
            {
                _wordIdx++;
                AddStar(words[_wordIdx], accent);
            }
        }

        /// <summary>Eski takımyıldızı söndürür, yenisini seçip ekrana yerleştirir.</summary>
        private void StartConstellation()
        {
            foreach (var old in _stars) FadeOut(old);
            _stars.Clear();
            if (_name != null)
            {
                var n = _name; _name = null;
                var f = new DoubleAnimation(0, TimeSpan.FromMilliseconds(900));
                f.Completed += (o, e) => _c.Children.Remove(n);
                n.BeginAnimation(UIElement.OpacityProperty, f);
            }

            // Son birkaç takımyıldız tekrar gelmesin
            var pool = new List<Constellation>();
            foreach (var c in Constellation.All) if (!_recent.Contains(c)) pool.Add(c);
            _con = pool[_rnd.Next(pool.Count)];
            _recent.Add(_con);
            if (_recent.Count > 5) _recent.RemoveAt(0);

            _pts = Fit(_con.Project(), _c.ActualWidth, _c.ActualHeight, _rnd);
            _order = _con.FillOrder();
            _adj = _con.Neighbors();
            _placed = new Star[_pts.Length];
            _next = 0;

        }

        /// <summary>Yansıtılmış noktaları ekranın söz alanına (saatin altı, alt çubuğun üstü) ölçekleyip yerleştirir.</summary>
        public static Point[] Fit(Point[] raw, double w, double h, Random rnd)
        {
            double minX = w * 0.06, maxX = w * 0.94, minY = h * 0.26, maxY = h * 0.80;
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (var p in raw) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
            double bw = Math.Max(1e-6, x1 - x0), bh = Math.Max(1e-6, y1 - y0);
            double aw = maxX - minX, ah = maxY - minY;
            var k = Math.Min(aw / bw, ah / bh) * (rnd == null ? 0.9 : 0.86 + rnd.NextDouble() * 0.12);
            double ox = minX + (aw - bw * k) * (rnd == null ? 0.5 : rnd.NextDouble());
            double oy = minY + (ah - bh * k) * (rnd == null ? 0.5 : rnd.NextDouble());
            var r = new Point[raw.Length];
            for (int i = 0; i < raw.Length; i++) r[i] = new Point(ox + (raw[i].X - x0) * k, oy + (raw[i].Y - y0) * k);

            // Çok yakın yıldızları (Orion'un kemeri, Akrep'in iğnesi) biraz it ki kelimeler üst üste binmesin
            var minD = w * 0.024;
            for (int it = 0; it < 40; it++)
            {
                bool moved = false;
                for (int i = 0; i < r.Length; i++)
                    for (int j = i + 1; j < r.Length; j++)
                    {
                        var d = r[j] - r[i];
                        var len = d.Length;
                        if (len >= minD) continue;
                        if (len < 0.01) { d = new Vector(1, 0); len = 1; }
                        var push = d / len * (minD - len) / 2;
                        r[i] -= push; r[j] += push;
                        moved = true;
                    }
                if (!moved) break;
            }
            for (int i = 0; i < r.Length; i++) r[i] = new Point(Math.Clamp(r[i].X, minX, maxX), Math.Clamp(r[i].Y, minY, maxY));
            return r;
        }

        private void ShowName()
        {
            double x0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (var p in _pts) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
            _name = new TextBlock
            {
                Text = _con.Name, FontFamily = new FontFamily("Georgia"), FontStyle = FontStyles.Italic,
                FontSize = 30, Foreground = Brushes.White, Opacity = 0, IsHitTestVisible = false,
                Effect = new DropShadowEffect { Color = Colors.White, BlurRadius = 18, ShadowDepth = 0, Opacity = 0.55 }
            };
            _name.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var x = Math.Clamp((x0 + x1) / 2 - _name.DesiredSize.Width / 2, 30, Math.Max(30, _c.ActualWidth - _name.DesiredSize.Width - 30));
            var y = Math.Min(y1 + 40, _c.ActualHeight * 0.86);
            Canvas.SetLeft(_name, x); Canvas.SetTop(_name, y);
            Panel.SetZIndex(_name, 2);
            _c.Children.Add(_name);
            _name.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.92, TimeSpan.FromMilliseconds(1200)) { BeginTime = TimeSpan.FromMilliseconds(400) });
        }

        private void AddStar(string word, Color accent)
        {
            if (_c.ActualWidth < 100) return;
            int si = -1;
            Point p;
            double size;
            if (_randomMode)
            {
                p = NextRandomPoint();
                size = (0.7 + _rnd.NextDouble() * 0.5) * 1.4; // %40 büyük
            }
            else
            {
                if (_con == null || _next >= _order.Length) StartConstellation();
                si = _order[_next++];
                p = _pts[si];
                // Gerçek parlaklığa göre: parlak yıldız (küçük kadir) daha büyük
                size = Math.Clamp(1.3 - _con.Stars[si].mag * 0.17, 0.55, 1.35) * 1.4; // %40 büyük
            }
            var glow = new DropShadowEffect { Color = Colors.White, BlurRadius = 20, ShadowDepth = 0, Opacity = 0.9 };
            var st = new Star
            {
                P = p,
                Phase = _rnd.NextDouble() * 6.28,
                Speed = 1.5 + _rnd.NextDouble() * 2.5,
                Born = _t,
                Shape = new Path
                {
                    Data = Sparkle, Fill = Brushes.White, Effect = glow, IsHitTestVisible = false,
                    RenderTransform = new ScaleTransform(0, 0)
                },
                Label = new TextBlock
                {
                    Text = word.Trim(',', '.', '!', '?', '"', '(', ')'),
                    FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White,
                    Opacity = 0, IsHitTestVisible = false,
                    Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 0, Opacity = 0.8, Color = Colors.Black }
                }
            };
            Canvas.SetLeft(st.Shape, p.X); Canvas.SetTop(st.Shape, p.Y);
            Canvas.SetLeft(st.Label, p.X + 8); Canvas.SetTop(st.Label, p.Y + 9);
            Panel.SetZIndex(st.Shape, 3);
            Panel.SetZIndex(st.Label, 2);

            if (_randomMode)
            {
                // Önceki yıldıza çizgi; bazen 2-3 öncekine de
                if (_stars.Count > 0) AddLine(_stars[_stars.Count - 1], st);
                if (_stars.Count > 3 && _rnd.NextDouble() < 0.3) AddLine(_stars[_stars.Count - 2 - _rnd.Next(2)], st);
            }
            else
            {
                // Takımyıldızın çizgileri: daha önce yerleşmiş komşu yıldızlara bağlan
                foreach (var j in _adj[si]) if (_placed[j] != null) AddLine(_placed[j], st);
                _placed[si] = st;
            }

            _c.Children.Add(st.Shape);
            _stars.Add(st);

            // Doğuş animasyonu: büyüyüp yerine oturur
            var sc = (ScaleTransform)st.Shape.RenderTransform;
            var pop = new DoubleAnimationUsingKeyFrames();
            pop.KeyFrames.Add(new EasingDoubleKeyFrame(size * 1.8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(180)), new QuadraticEase()));
            pop.KeyFrames.Add(new EasingDoubleKeyFrame(size, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(520)), new CubicEase()));
            sc.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, pop);

            // Halka en yeni yıldıza kayar
            Canvas.SetLeft(_ring, p.X - 23); Canvas.SetTop(_ring, p.Y - 23);
            _ring.Opacity = 0.85;

            ShowBig(word, p, accent);

            if (_randomMode)
            {
                // Eski yıldızları soldur
                while (_stars.Count > RandomMaxStars) { var old = _stars[0]; _stars.RemoveAt(0); FadeOut(old); }
                return;
            }
            // İsim şekil yarılanınca belirir; tamamlanınca hemen yenisi başladığından ancak böyle okunacak kadar kalır
            if (_name == null && _next >= Math.Max(3, (_order.Length + 1) / 2)) ShowName();
        }

        /// <summary>Rastgele mod: bir öncekinin yanına, aşağı yukarı aynı yönde, kenara gelince ortaya dönerek.</summary>
        private Point NextRandomPoint()
        {
            double w = _c.ActualWidth, h = _c.ActualHeight;
            double minX = w * 0.12, maxX = w * 0.88, minY = h * 0.30, maxY = h * 0.74;
            if (_stars.Count == 0)
            {
                _dir = _rnd.NextDouble() * Math.PI * 2;
                return new Point(minX + (maxX - minX) * (0.25 + _rnd.NextDouble() * 0.2), minY + (maxY - minY) * (0.3 + _rnd.NextDouble() * 0.4));
            }
            var last = _stars[_stars.Count - 1].P;
            for (int tries = 0; tries < 12; tries++)
            {
                var ang = _dir + (_rnd.NextDouble() - 0.5) * 2.2;
                var step = 85 + _rnd.NextDouble() * 110;
                var p = new Point(last.X + Math.Cos(ang) * step, last.Y + Math.Sin(ang) * step * 0.75);
                if (p.X < minX || p.X > maxX || p.Y < minY || p.Y > maxY)
                {
                    _dir = Math.Atan2((minY + maxY) / 2 - last.Y, (minX + maxX) / 2 - last.X) + (_rnd.NextDouble() - 0.5) * 1.2;
                    continue;
                }
                bool clash = false;
                foreach (var s in _stars) if ((s.P - p).Length < 55) { clash = true; break; }
                if (clash) continue;
                _dir = ang;
                return p;
            }
            return new Point(Math.Clamp(last.X + (_rnd.NextDouble() - 0.5) * 160, minX, maxX), Math.Clamp(last.Y + (_rnd.NextDouble() - 0.5) * 120, minY, maxY));
        }

        private void AddLine(Star from, Star to)
        {
            var line = new Line
            {
                X1 = from.P.X, Y1 = from.P.Y, X2 = from.P.X, Y2 = from.P.Y,
                Stroke = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)),
                StrokeThickness = 1.54, IsHitTestVisible = false // %40 kalın
            };
            Panel.SetZIndex(line, 1);
            _c.Children.Add(line);
            from.Lines.Add(line);
            to.Lines.Add(line);
            var d = TimeSpan.FromMilliseconds(320);
            line.BeginAnimation(Line.X2Property, new DoubleAnimation(to.P.X, d) { EasingFunction = new CubicEase() });
            line.BeginAnimation(Line.Y2Property, new DoubleAnimation(to.P.Y, d) { EasingFunction = new CubicEase() });
        }

        private void ShowBig(string word, Point p, Color accent)
        {
            if (_big != null)
            {
                var old = _big;
                var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(350));
                fade.Completed += (s, e) => _c.Children.Remove(old);
                old.BeginAnimation(UIElement.OpacityProperty, fade);
            }
            var glowColor = Color.FromRgb((byte)(accent.R + (255 - accent.R) / 2), (byte)(accent.G + (255 - accent.G) / 2), (byte)(accent.B + (255 - accent.B) / 2));
            _big = new TextBlock
            {
                Text = word,
                FontSize = 64,
                FontWeight = FontWeights.Black,
                Foreground = Brushes.White,
                IsHitTestVisible = false,
                Opacity = 0,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(0.85, 0.85),
                Effect = new DropShadowEffect { Color = glowColor, BlurRadius = 28, ShadowDepth = 0, Opacity = 0.9 }
            };
            _big.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var bw = _big.DesiredSize.Width;
            // Kelime yıldızın biraz altında ve yanında; ekran dışına taşmasın
            var x = Math.Clamp(p.X - bw * 0.35, 30, Math.Max(30, _c.ActualWidth - bw - 30));
            var y = p.Y + 26;
            if (y > _c.ActualHeight * 0.82) y = p.Y - 100;
            Canvas.SetLeft(_big, x); Canvas.SetTop(_big, y);
            Panel.SetZIndex(_big, 4);
            _c.Children.Add(_big);
            _big.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)));
            var sc = (ScaleTransform)_big.RenderTransform;
            var grow = new DoubleAnimation(1, TimeSpan.FromMilliseconds(380)) { EasingFunction = new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut } };
            sc.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        }

        private void Twinkle(double beat)
        {
            for (int i = 0; i < _stars.Count; i++)
            {
                var s = _stars[i];
                // eski yıldızlar biraz daha sönük
                var age = (_stars.Count - 1 - i) / (double)MaxStars;
                var baseA = 1.0 - Math.Min(1, age) * (_randomMode ? 0.55 : 0.3);
                s.Shape.Opacity = baseA * (0.7 + 0.3 * Math.Sin(_t * s.Speed + s.Phase)) + beat * 0.15;
            }
            if (_ring.Opacity > 0)
            {
                var rs = (ScaleTransform)_ring.RenderTransform;
                rs.ScaleX = rs.ScaleY = 1.0 + beat * 0.35 + 0.05 * Math.Sin(_t * 3);
            }
        }

        private void FadeOut(Star s)
        {
            var d = TimeSpan.FromMilliseconds(_randomMode ? 720 : 900);
            var a = new DoubleAnimation(0, d);
            a.Completed += (o, e) => RemoveNow(s);
            s.Shape.BeginAnimation(UIElement.OpacityProperty, a);
            s.Label.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, d));
            foreach (var ln in s.Lines) ln.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, d));
        }

        private void RemoveNow(Star s)
        {
            _c.Children.Remove(s.Shape);
            _c.Children.Remove(s.Label);
            foreach (var ln in s.Lines) _c.Children.Remove(ln);
        }
    }
}
