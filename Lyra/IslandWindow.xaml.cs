using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Lyra
{
    public partial class IslandWindow : Window
    {
        private enum Mode { Idle, Compact, Hover, Expanded }

        private readonly App _app;
        private Mode _mode = Mode.Idle;
        private bool _mouseInside;
        private readonly DispatcherTimer _collapseTimer;
        private readonly DispatcherTimer _peekTimer;
        private readonly DispatcherTimer _topmostTimer;
        private readonly List<Rectangle> _compactBars = new List<Rectangle>();
        private readonly List<Rectangle> _hoverBars = new List<Rectangle>();
        private readonly List<Rectangle> _expBars = new List<Rectangle>();
        private double _phase;
        private bool _peeking;
        private int _lastLyricIdx = -2;

        private readonly System.Windows.Forms.Screen _screen;

        public IslandWindow(App app, System.Windows.Forms.Screen screen)
        {
            _app = app;
            _screen = screen;
            InitializeComponent();

            MakeBars(CompactEq, _compactBars, 4, 3, 16);
            MakeBars(HoverEq, _hoverBars, 4, 3, 20);
            MakeBars(ExpEq, _expBars, 5, 3, 22);

            _collapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            _collapseTimer.Tick += (s, e) => { _collapseTimer.Stop(); if (!_mouseInside) GoBase(); };
            _peekTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
            _peekTimer.Tick += (s, e) => { _peekTimer.Stop(); _peeking = false; if (!_mouseInside && _mode == Mode.Hover) GoBase(); };
            _topmostTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _topmostTimer.Tick += (s, e) => Native.BringTopmost(this);

            SourceInitialized += (s, e) =>
            {
                Native.AddExStyle(this, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
            };
            Loaded += (s, e) => { Reposition(); _topmostTimer.Start(); OnFullscreen(); };
            DpiChanged += (s, e) => Dispatcher.BeginInvoke(new Action(Reposition));
            Pill.SizeChanged += (s, e) => UpdateClip();

            Pill.MouseEnter += (s, e) =>
            {
                _mouseInside = true; _collapseTimer.Stop();
                if (_mode != Mode.Expanded) SetMode(App.Media.HasSession ? Mode.Hover : Mode.Idle);
            };
            Pill.MouseLeave += (s, e) => { _mouseInside = false; _collapseTimer.Start(); };
            Pill.MouseLeftButtonUp += (s, e) =>
            {
                if (_mode != Mode.Expanded && e.OriginalSource is DependencyObject d && !IsInButton(d))
                    SetMode(Mode.Expanded);
            };
            Pill.MouseWheel += (s, e) =>
            {
                // Tekerlek: aşağı = aç, yukarı = kapat
                if (e.Delta < 0 && _mode != Mode.Expanded) SetMode(Mode.Expanded);
                else if (e.Delta > 0 && _mode == Mode.Expanded) GoBase();
            };

            BtnPlay.Click += (s, e) => App.Media.PlayPause();
            BtnNext.Click += (s, e) => App.Media.Next();
            BtnPrev.Click += (s, e) => App.Media.Previous();
            BtnLyrics.Click += (s, e) => { GoBase(); _app.ShowLyrics(_screen); };
            BtnDesktop.Click += (s, e) => _app.ToggleDesktop(_screen);
            BtnSettings.Click += (s, e) => { GoBase(); _app.ShowSettings(_screen); };
            ProgressHost.MouseLeftButtonDown += (s, e) =>
            {
                var t = App.Media.Track;
                if (t == null || t.Duration <= TimeSpan.Zero) return;
                var f = Math.Clamp(e.GetPosition(ProgressHost).X / ProgressHost.ActualWidth, 0, 1);
                App.Media.Seek(TimeSpan.FromSeconds(t.Duration.TotalSeconds * f));
                e.Handled = true;
            };

            App.Media.TrackChanged += OnTrack;
            App.Media.StateChanged += OnState;
            App.Frame += OnFrame;
            App.WeatherChanged += OnWeather;
            App.LyricsChanged += () => _lastLyricIdx = -2;
            App.FullscreenChanged += OnFullscreen;

            Closed += (s, e) =>
            {
                App.Media.TrackChanged -= OnTrack;
                App.Media.StateChanged -= OnState;
                App.Frame -= OnFrame;
                App.WeatherChanged -= OnWeather;
                App.FullscreenChanged -= OnFullscreen;
                _topmostTimer.Stop();
            };

            OnTrack();
            OnWeather();
            SetMode(Mode.Idle, animate: false);
        }

        private static bool IsInButton(DependencyObject d)
        {
            while (d != null)
            {
                if (d is Button) return true;
                d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return false;
        }

        private void OnFullscreen()
        {
            // Sadece tam ekran uygulamanın olduğu monitördeki ada gizlenir
            if (App.IsFullscreenOn(_screen)) { if (IsVisible) Hide(); }
            else if (!IsVisible) { Show(); Reposition(); Native.BringTopmost(this); }
        }

        private void UpdateClip()
        {
            double w = Pill.ActualWidth, h = Pill.ActualHeight;
            if (w <= 0 || h <= 0) return;
            var r = Math.Min(Pill.CornerRadius.BottomLeft, h / 2);
            if (!Classic)
            {
                Pill.Clip = new RectangleGeometry(new Rect(0, 0, w, h), r, r);
                return;
            }
            // Klasik: üst köşeler düz, alt köşeler yuvarlak
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(0, 0), true, true);
                c.LineTo(new Point(w, 0), false, false);
                c.LineTo(new Point(w, h - r), false, false);
                c.ArcTo(new Point(w - r, h), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
                c.LineTo(new Point(r, h), false, false);
                c.ArcTo(new Point(0, h - r), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
            }
            g.Freeze();
            Pill.Clip = g;
        }

        public void ApplySettings()
        {
            var sc = Math.Clamp(App.Settings.IslandScale, 0.8, 1.4);
            PillScale.ScaleX = PillScale.ScaleY = sc;
            Width = 600 * sc;
            Height = 360 * sc;
            ApplyShape();
            if (IsLoaded) Reposition();
            WeatherStrip.Visibility = App.Settings.WeatherEnabled ? Visibility.Visible : Visibility.Collapsed;
            SetMode(_mode, animate: false);
        }

        private bool Classic => App.Settings.IslandShape == "Classic";

        private void ApplyShape()
        {
            PillHost.Margin = Classic ? new Thickness(0) : new Thickness(0, 8, 0, 0);
            Pill.BorderThickness = Classic ? new Thickness(1, 0, 1, 1) : new Thickness(1);
        }

        /// <summary>Adayı kendi monitörünün üst ortasına yerleştirir (piksel koordinatlarıyla, her DPI'da doğru).</summary>
        private void Reposition()
        {
            var b = _screen.Bounds;
            var scale = Native.MonitorScale(b);
            int wpx = (int)Math.Round(Width * scale), hpx = (int)Math.Round(Height * scale);
            Native.PlaceWindow(this, b.Left + (b.Width - wpx) / 2, b.Top, wpx, hpx);
        }

        private void GoBase()
        {
            if (_peeking && App.Media.HasSession) { SetMode(Mode.Hover); return; }
            SetMode(App.Media.HasSession ? Mode.Compact : Mode.Idle);
        }

        private void SetMode(Mode m, bool animate = true)
        {
            _mode = m;
            double w, h, r;
            bool weather = App.Settings.WeatherEnabled && App.Weather != null;
            switch (m)
            {
                case Mode.Compact: w = 250; h = 36; r = 18; break;
                case Mode.Hover: w = 380; h = 62; r = 26; break;
                case Mode.Expanded:
                    w = 440; r = 30;
                    h = App.Media.HasSession ? (weather ? 318 : 236) : (weather ? 130 : 70);
                    break;
                default: w = weather ? 210 : 140; h = 34; r = 17; break;
            }
            Pill.CornerRadius = Classic ? new CornerRadius(0, 0, r, r) : new CornerRadius(r);
            UpdateClip();

            IdleView.Visibility = m == Mode.Idle ? Visibility.Visible : Visibility.Collapsed;
            CompactView.Visibility = m == Mode.Compact ? Visibility.Visible : Visibility.Collapsed;
            HoverView.Visibility = m == Mode.Hover ? Visibility.Visible : Visibility.Collapsed;
            ExpandedView.Visibility = m == Mode.Expanded ? Visibility.Visible : Visibility.Collapsed;
            if (m == Mode.Expanded)
            {
                // Medya yoksa sadece hava durumu göster
                var has = App.Media.HasSession;
                foreach (UIElement c in ExpandedView.Children)
                    if (!ReferenceEquals(c, WeatherStrip)) c.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
                WeatherStrip.Margin = has ? new Thickness(0, 10, 0, 0) : new Thickness(0);
                WeatherStrip.Visibility = weather ? Visibility.Visible : Visibility.Collapsed;
                // Yüksekliği içeriğe göre ölç ki hiçbir şey kesilmesin
                // (DesiredSize kenar boşluklarını zaten içerir; +2 çerçeve için)
                ExpandedView.Measure(new Size(w - 2, double.PositiveInfinity));
                h = Math.Ceiling(ExpandedView.DesiredSize.Height + 2);
            }

            var content = m switch { Mode.Compact => (UIElement)CompactView, Mode.Hover => HoverView, Mode.Expanded => ExpandedView, _ => IdleView };
            if (animate)
            {
                var ease = new BackEase { Amplitude = 0.25, EasingMode = EasingMode.EaseOut };
                var dur = TimeSpan.FromMilliseconds(380);
                Pill.BeginAnimation(WidthProperty, new DoubleAnimation(w, dur) { EasingFunction = ease });
                Pill.BeginAnimation(HeightProperty, new DoubleAnimation(h, dur) { EasingFunction = ease });
                content.Opacity = 0;
                content.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(260)) { BeginTime = TimeSpan.FromMilliseconds(90) });
            }
            else
            {
                Pill.BeginAnimation(WidthProperty, null);
                Pill.BeginAnimation(HeightProperty, null);
                Pill.Width = w; Pill.Height = h;
                content.BeginAnimation(OpacityProperty, null);
                content.Opacity = 1;
            }
        }

        private void OnTrack()
        {
            var t = App.Media.Track;
            var has = App.Media.HasSession;
            if (has)
            {
                var brush = t.Cover != null ? new ImageBrush(t.Cover) { Stretch = Stretch.UniformToFill } : null;
                CompactCover.Fill = (Brush)brush ?? new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33));
                HoverCoverBox.Background = (Brush)brush?.Clone() ?? new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33));
                ExpCoverBox.Background = (Brush)brush?.Clone() ?? new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33));
                CompactTitle.Text = t.Title;
                HoverTitle.Text = ExpTitle.Text = t.Title;
                HoverArtist.Text = ExpArtist.Text = t.Artist;
                var src = App.Media.SourceName;
                ExpSource.Text = string.IsNullOrEmpty(src) ? "ŞİMDİ ÇALIYOR" : (src.ToUpperInvariant() + " · ŞİMDİ ÇALIYOR");
                CoverGlow.Color = t.Accent;
                TintStop.Color = ColorUtil.WithAlpha(t.Accent, 0x70);
                foreach (var b in _compactBars) b.Fill = new SolidColorBrush(t.Accent);
                foreach (var b in _hoverBars) b.Fill = new SolidColorBrush(t.Accent);
                foreach (var b in _expBars) b.Fill = new SolidColorBrush(t.Accent);

                // Yeni şarkıda kısa süreli göster
                if (!_mouseInside && _mode != Mode.Expanded && App.Media.IsPlaying)
                {
                    _peeking = true;
                    SetMode(Mode.Hover);
                    _peekTimer.Stop(); _peekTimer.Start();
                    return;
                }
            }
            if (_mode != Mode.Expanded && !_mouseInside) GoBase();
            else if (_mode == Mode.Expanded) SetMode(Mode.Expanded, animate: false);
        }

        private void OnState()
        {
            BtnPlay.Content = App.Media.IsPlaying ? "" : "";
            if (!_mouseInside && _mode != Mode.Expanded && !_peeking)
            {
                var want = App.Media.HasSession ? Mode.Compact : Mode.Idle;
                if (want != _mode) SetMode(want);
            }
        }

        private void OnWeather()
        {
            var w = App.Weather;
            if (w == null) { IdleWeather.Text = ""; return; }
            IdleWeather.Text = WeatherService.Icon(w.Code) + "  " + Math.Round(w.Temp) + "°";
            WCity.Text = w.City;
            WNow.Text = WeatherService.Icon(w.Code) + " " + Math.Round(w.Temp) + "°";
            WInfo.Text = (w.RainAlert ?? WeatherService.Describe(w.Code)) + " · Y " + Math.Round(w.High) + "° D " + Math.Round(w.Low) + "°";
            WHours.Children.Clear();
            foreach (var h in w.Hours)
            {
                var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                sp.Children.Add(new TextBlock { Text = h.Time.ToString("HH"), FontSize = 10, Opacity = 0.55, HorizontalAlignment = HorizontalAlignment.Center });
                sp.Children.Add(new TextBlock { Text = WeatherService.Icon(h.Code), FontSize = 15, FontFamily = new FontFamily("Segoe UI Symbol"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 1, 0, 1) });
                sp.Children.Add(new TextBlock { Text = Math.Round(h.Temp) + "°", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center });
                WHours.Children.Add(sp);
            }
            if (_mode == Mode.Idle || _mode == Mode.Expanded) SetMode(_mode, animate: false);
        }

        private static void MakeBars(Panel host, List<Rectangle> list, int n, double w, double maxH)
        {
            for (int i = 0; i < n; i++)
            {
                var r = new Rectangle
                {
                    Width = w, Height = 3, RadiusX = w / 2, RadiusY = w / 2,
                    Margin = new Thickness(i == 0 ? 0 : 2.5, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Fill = new SolidColorBrush(Color.FromRgb(0xE8, 0x5D, 0x3F)),
                    Tag = maxH
                };
                list.Add(r);
                host.Children.Add(r);
            }
        }

        private void OnFrame()
        {
            if (!IsVisible) return;
            var playing = App.Media.IsPlaying;
            _phase += 0.016;

            if (_mode == Mode.Idle) IdleClock.Text = DateTime.Now.ToString("HH:mm");

            if (_mode == Mode.Compact && playing) CompactSpin.Angle = (CompactSpin.Angle + 1.2) % 360;

            var bars = _mode switch { Mode.Compact => _compactBars, Mode.Hover => _hoverBars, Mode.Expanded => _expBars, _ => null };
            if (bars != null)
            {
                var lvl = playing ? Math.Max(App.Audio.Level, 0.08) : 0;
                var beat = App.Audio.Beat;
                for (int i = 0; i < bars.Count; i++)
                {
                    var maxH = (double)bars[i].Tag;
                    var wob = 0.55 + 0.45 * Math.Sin(_phase * (5.3 + i * 1.7) + i * 1.9);
                    var target = playing ? 3 + (maxH - 3) * Math.Clamp(lvl * wob + beat * 0.35 * ((i + 1) % 2), 0, 1) : 3;
                    bars[i].Height += (target - bars[i].Height) * 0.35;
                }
            }

            var t = App.Media.Track;
            if (t != null)
            {
                Tint.Opacity = playing ? 0.55 + App.Audio.Beat * 0.45 : 0.35;
                if (_mode == Mode.Expanded)
                {
                    var pos = App.Media.Position;
                    ExpElapsed.Text = Fmt(pos);
                    ExpTotal.Text = t.Duration > TimeSpan.Zero ? Fmt(t.Duration) : "--:--";
                    var f = t.Duration > TimeSpan.Zero ? Math.Clamp(pos.TotalSeconds / t.Duration.TotalSeconds, 0, 1) : 0;
                    ProgressFill.Width = ProgressHost.ActualWidth * f;
                    UpdateLyric(pos);
                }
            }
            else Tint.Opacity = 0;
        }

        private void UpdateLyric(TimeSpan pos)
        {
            var l = App.CurrentLyrics;
            int idx = l == null ? -1 : l.IndexAt(pos + TimeSpan.FromMilliseconds(250));
            if (idx == _lastLyricIdx) return;
            _lastLyricIdx = idx;
            string text;
            if (l == null) text = "";
            else if (!l.Synced) text = l.Plain != null && l.Plain.StartsWith("♪") ? l.Plain : "";
            else if (idx < 0) text = "♪";
            else text = string.IsNullOrWhiteSpace(l.Lines[idx].Text) ? "♪" : l.Lines[idx].Text;
            ExpLyric.Text = text;
            ExpLyric.Opacity = 0;
            ExpLyric.BeginAnimation(OpacityProperty, new DoubleAnimation(0.95, TimeSpan.FromMilliseconds(250)));
        }

        public static string Fmt(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : $"{(int)t.TotalMinutes}:{t.Seconds:00}";
    }
}
