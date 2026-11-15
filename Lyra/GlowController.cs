using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using WF = System.Windows.Forms;

namespace Lyra
{
    /// <summary>
    /// Ekran kenarlarında müziğin ritmine göre yanan ışık. Her monitörde 4 ince, tıklanamaz pencere.
    /// Renkler albüm kapağının paletinden gelir ve ekranın çevresinde yavaşça akar.
    /// </summary>
    public class GlowController
    {
        private const double ThickDip = 90;
        private const int Stops = 7;     // kenar boyunca renk durağı
        private const int PalN = 8;      // ekran çevresindeki palet örnekleri

        private class Edge
        {
            public Window Win;
            public Rectangle Rect;
            public LinearGradientBrush Color;
            public LinearGradientBrush Mask;
            public double P0, P1;          // çevre üzerindeki başlangıç/bitiş (0..1)
            public int Side;
            public WF.Screen Screen;
        }

        private readonly List<Edge> _edges = new();
        private bool _visible;
        private double _level, _flow;
        private readonly Color[] _pal = new Color[PalN];
        private string _sig;

        public GlowController()
        {
            for (int i = 0; i < PalN; i++) _pal[i] = Color.FromRgb(0xE8, 0x5D, 0x3F);
            App.Frame += OnFrame;
            App.FullscreenChanged += Sync;
            App.Media.StateChanged += Sync;
        }

        /// <summary>Monitörler değiştiyse pencereleri yeniden kurar.</summary>
        public void Rebuild()
        {
            var screens = App.Screens();
            var sig = string.Join(";", screens.ConvertAll(s => s.DeviceName + s.Bounds));
            if (sig == _sig) return;
            _sig = sig;
            foreach (var e in _edges) e.Win.Close();
            _edges.Clear();
            foreach (var sc in screens)
            {
                var b = sc.Bounds;
                double per = 2.0 * (b.Width + b.Height);
                double top = b.Width / per, right = b.Height / per;
                // saat yönünde: üst (sol→sağ), sağ (üst→alt), alt (sağ→sol), sol (alt→üst)
                _edges.Add(Make(sc, 0, 0, top));
                _edges.Add(Make(sc, 3, top, top + right));
                _edges.Add(Make(sc, 1, top + right, 2 * top + right));
                _edges.Add(Make(sc, 2, 2 * top + right, 1));
            }
        }

        private Edge Make(WF.Screen sc, int side, double p0, double p1)
        {
            // Kenar boyunca renk geçişi
            var color = new LinearGradientBrush();
            (color.StartPoint, color.EndPoint) = side switch
            {
                0 => (new Point(0, 0.5), new Point(1, 0.5)),
                3 => (new Point(0.5, 0), new Point(0.5, 1)),
                1 => (new Point(1, 0.5), new Point(0, 0.5)),
                _ => (new Point(0.5, 1), new Point(0.5, 0)),
            };
            for (int i = 0; i < Stops; i++) color.GradientStops.Add(new GradientStop(Colors.Transparent, i / (double)(Stops - 1)));

            // Kenardan içeri doğru solma
            var mask = new LinearGradientBrush();
            (mask.StartPoint, mask.EndPoint) = side switch
            {
                0 => (new Point(0.5, 0), new Point(0.5, 1)),
                1 => (new Point(0.5, 1), new Point(0.5, 0)),
                2 => (new Point(0, 0.5), new Point(1, 0.5)),
                _ => (new Point(1, 0.5), new Point(0, 0.5)),
            };
            mask.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(255, 0, 0, 0), 0));
            mask.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(110, 0, 0, 0), 0.2));
            mask.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0, 0, 0, 0), 0.6));

            var rect = new Rectangle { Fill = color, OpacityMask = mask, Opacity = 0, IsHitTestVisible = false };
            var w = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                Topmost = true,
                ShowInTaskbar = false,
                ShowActivated = false,
                ResizeMode = ResizeMode.NoResize,
                Focusable = false,
                IsHitTestVisible = false,
                Content = rect,
                Title = "Lyra Glow",
                Width = 10,
                Height = 10
            };
            var edge = new Edge { Win = w, Rect = rect, Color = color, Mask = mask, P0 = p0, P1 = p1, Side = side, Screen = sc };
            w.SourceInitialized += (s, e) =>
                Native.AddExStyle(w, Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
            w.Loaded += (s, e) => Place(edge);
            w.DpiChanged += (s, e) => w.Dispatcher.BeginInvoke(new Action(() => Place(edge)));
            return edge;
        }

        private static void Place(Edge e)
        {
            var b = e.Screen.Bounds;
            int t = (int)Math.Round(ThickDip * Native.MonitorScale(b));
            switch (e.Side)
            {
                case 0: Native.PlaceWindow(e.Win, b.Left, b.Top, b.Width, t); break;
                case 1: Native.PlaceWindow(e.Win, b.Left, b.Bottom - t, b.Width, t); break;
                case 2: Native.PlaceWindow(e.Win, b.Left, b.Top, t, b.Height); break;
                default: Native.PlaceWindow(e.Win, b.Right - t, b.Top, t, b.Height); break;
            }
        }

        public void Show() { _visible = true; Rebuild(); Sync(); }
        public void Hide() { _visible = false; Sync(); }

        private void Sync()
        {
            foreach (var e in _edges)
            {
                bool on = _visible && App.Media.IsPlaying && !App.IsFullscreenOn(e.Screen);
                if (on && !e.Win.IsVisible) { e.Win.Show(); Place(e); Native.BringTopmost(e.Win); }
                else if (!on && e.Win.IsVisible) e.Win.Hide();
            }
        }

        private void OnFrame()
        {
            if (!_visible || _edges.Count == 0) return;
            bool any = false;
            foreach (var e in _edges) if (e.Win.IsVisible) { any = true; break; }
            if (!any) return;

            // Paleti yumuşakça yeni şarkının renklerine geçir
            var pal = App.Media.Track?.Palette;
            for (int i = 0; i < PalN; i++)
                _pal[i] = Lerp(_pal[i], ColorUtil.Sample(pal, i / (double)PalN), 0.03);

            var target = Math.Clamp(App.Audio.Beat * 0.8 + App.Audio.Level * 0.35, 0, 1) * Math.Clamp(App.Settings.BeatGlowIntensity, 0.2, 1.5);
            _level = target > _level ? _level + (target - _level) * 0.45 : _level * 0.93;
            _flow += 0.0007 + App.Audio.Beat * 0.0012; // vuruşlarda renkler biraz daha hızlı akar

            foreach (var e in _edges)
            {
                if (!e.Win.IsVisible) continue;
                for (int i = 0; i < Stops; i++)
                {
                    var p = e.P0 + (e.P1 - e.P0) * i / (Stops - 1);
                    e.Color.GradientStops[i].Color = ColorUtil.Sample(_pal, p + _flow);
                }
                e.Mask.GradientStops[1].Offset = 0.12 + 0.25 * _level;
                e.Mask.GradientStops[1].Color = System.Windows.Media.Color.FromArgb((byte)(90 + 110 * Math.Min(1, _level)), 0, 0, 0);
                e.Mask.GradientStops[2].Offset = 0.3 + 0.7 * Math.Min(1, _level);
                e.Rect.Opacity = Math.Min(1, 0.12 + _level * 0.95);
            }
        }

        private static Color Lerp(Color a, Color b, double t) => System.Windows.Media.Color.FromRgb(
            (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

        public void Close()
        {
            App.Frame -= OnFrame;
            foreach (var e in _edges) e.Win.Close();
        }
    }
}
