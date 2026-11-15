using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Lyra
{
    /// <summary>Tam ekran, senkronize şarkı sözleri (Needle'daki kilit ekranı sözlerinin karşılığı).</summary>
    public partial class LyricsWindow : Window
    {
        private readonly List<TextBlock> _blocks = new List<TextBlock>();
        private int _idx = -2;
        private double _scrollY, _targetY;
        private double _t;
        private DateTime _lastMouse = DateTime.MinValue;
        private readonly DispatcherTimer _hideTimer;

        private readonly StarLyrics _starLyrics;

        /// <summary>"GEORGE MICHAEL" → "G E O R G E   M I C H A E L"</summary>
        private static string Spaced(string s)
        {
            var sb = new System.Text.StringBuilder();
            // Türkçe kurallar (i → İ) sadece Türkçe harf varsa; yoksa "Michael" → "MİCHAEL" olur
            s ??= "";
            var tr = s.IndexOfAny("çğıöşüÇĞİÖŞÜ".ToCharArray()) >= 0;
            foreach (var ch in s.ToUpper(tr ? new System.Globalization.CultureInfo("tr-TR") : System.Globalization.CultureInfo.InvariantCulture))
                sb.Append(ch == ' ' ? "   " : ch + " ");
            return sb.ToString().TrimEnd();
        }

        private readonly FrameRunner _led;
        private System.Windows.Forms.Screen _screen;
        private bool _seeking, _volDrag;
        private int _volTick;

        public LyricsWindow(System.Windows.Forms.Screen screen)
        {
            InitializeComponent();
            _screen = screen;
            _starLyrics = new StarLyrics(StarsCanvas);
            _led = new FrameRunner(LedCanvas);
            // Pencere oluşunca istenen monitöre taşı ve orada tam ekran yap
            SourceInitialized += (s, e) => MoveToScreen(_screen);

            // Oynatma çubuğu: tıkla ya da sürükle
            SeekHost.MouseLeftButtonDown += (s, e) => { _seeking = true; SeekHost.CaptureMouse(); SeekPreview(e.GetPosition(SeekHost).X); e.Handled = true; };
            SeekHost.MouseMove += (s, e) => { if (_seeking) SeekPreview(e.GetPosition(SeekHost).X); };
            SeekHost.MouseLeftButtonUp += (s, e) =>
            {
                if (!_seeking) return;
                _seeking = false; SeekHost.ReleaseMouseCapture();
                var t = App.Media.Track;
                if (t != null && t.Duration > TimeSpan.Zero)
                    App.Media.Seek(TimeSpan.FromSeconds(t.Duration.TotalSeconds * Frac(e.GetPosition(SeekHost).X, SeekHost)));
                _starLyrics.Reset();
            };

            // Ses: tıkla ya da sürükle, tekerlekle de değişir
            VolHost.MouseLeftButtonDown += (s, e) => { _volDrag = true; VolHost.CaptureMouse(); SetVol(Frac(e.GetPosition(VolHost).X, VolHost)); e.Handled = true; };
            VolHost.MouseMove += (s, e) => { if (_volDrag) SetVol(Frac(e.GetPosition(VolHost).X, VolHost)); };
            VolHost.MouseLeftButtonUp += (s, e) => { _volDrag = false; VolHost.ReleaseMouseCapture(); };
            VolumeRow.MouseWheel += (s, e) => SetVol(VolumeService.Get() + (e.Delta > 0 ? 0.05 : -0.05));
            BtnMute.Click += (s, e) => { VolumeService.ToggleMute(); ShowVol(); };
            ShowVol();
            Native.SetThreadExecutionState(Native.ES_CONTINUOUS | Native.ES_DISPLAY_REQUIRED | Native.ES_SYSTEM_REQUIRED);

            KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) Close();
                else if (e.Key == Key.Space) App.Media.PlayPause();
                else if (e.Key == Key.Right) App.Media.Next();
                else if (e.Key == Key.Left) App.Media.Previous();
                else if (e.Key == Key.Up) SetVol(VolumeService.Get() + 0.05);
                else if (e.Key == Key.Down) SetVol(VolumeService.Get() - 0.05);
            };
            BtnClose.Click += (s, e) => Close();
            BtnPlay.Click += (s, e) => App.Media.PlayPause();
            BtnNext.Click += (s, e) => App.Media.Next();
            BtnPrev.Click += (s, e) => App.Media.Previous();
            BtnStyle.Click += (s, e) =>
            {
                App.Settings.LyricsStyle = App.Settings.LyricsStyle switch { "Lines" => "Stars", "Stars" => "StarsRandom", "StarsRandom" => "BigWords", _ => "Lines" };
                App.Settings.Save(); ApplyStyle();
            };
            BtnBg.Click += (s, e) =>
            {
                App.Settings.LyricsBackground = App.Settings.LyricsBackground switch { "Aura" => "Cover", "Cover" => "Black", _ => "Aura" };
                App.Settings.Save(); ApplyStyle();
            };

            _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            _hideTimer.Tick += (s, e) =>
            {
                _hideTimer.Stop();
                if (_seeking || _volDrag) { _hideTimer.Start(); return; } // sürüklerken gizleme
                FadeUi(false); Cursor = Cursors.None;
            };
            MouseMove += (s, e) =>
            {
                if ((DateTime.Now - _lastMouse).TotalMilliseconds < 50) return;
                _lastMouse = DateTime.Now;
                Cursor = null;
                FadeUi(true);
                _hideTimer.Stop(); _hideTimer.Start();
            };

            App.Media.TrackChanged += OnTrack;
            App.Media.StateChanged += OnState;
            App.LyricsChanged += BuildLines;
            App.Frame += OnFrame;
            SizeChanged += (s, e) => { Lines.Width = ActualWidth; _idx = -2; ShowVol(); };
            Closed += (s, e) =>
            {
                App.Media.TrackChanged -= OnTrack;
                App.Media.StateChanged -= OnState;
                App.LyricsChanged -= BuildLines;
                App.Frame -= OnFrame;
                Native.SetThreadExecutionState(Native.ES_CONTINUOUS);
            };

            ApplyStyle();
            OnTrack();
            OnState();
            BuildLines();
            FadeUi(true);
            _hideTimer.Start();
        }

        private void FadeUi(bool show)
        {
            var a = new DoubleAnimation(show ? 1 : 0, TimeSpan.FromMilliseconds(250));
            Controls.BeginAnimation(OpacityProperty, a);
            Options.BeginAnimation(OpacityProperty, a);
            ProgressRow.BeginAnimation(OpacityProperty, a);
            VolumeRow.BeginAnimation(OpacityProperty, a);
        }

        private void ApplyStyle()
        {
            var style = App.Settings.LyricsStyle;
            var big = style == "BigWords";
            var stars = style == "Stars" || style == "StarsRandom";
            _starLyrics.RandomMode = style == "StarsRandom";
            LinesCanvas.Visibility = big || stars ? Visibility.Collapsed : Visibility.Visible;
            BigText.Visibility = big ? Visibility.Visible : Visibility.Collapsed;
            StarsView.Visibility = stars ? Visibility.Visible : Visibility.Collapsed;
            _starLyrics.Reset();
            BtnStyle.Content = "Stil: " + (big ? "Büyük kelimeler" : stars ? (style == "StarsRandom" ? "Yıldızlar (rastgele)" : "Yıldızlar (takımyıldız)") : "Satırlar");
            var bg = App.Settings.LyricsBackground;
            BtnBg.Content = "Arka plan: " + (bg == "Cover" ? "Kapak" : bg == "Black" ? "Siyah" : "Beyaz şerit");
            var aura = bg == "Aura";
            BgTint.Visibility = aura ? Visibility.Visible : Visibility.Collapsed;
            BgCover.Visibility = bg == "Cover" || aura ? Visibility.Visible : Visibility.Collapsed;
            BgCover.Opacity = aura ? 0.4 : 0.55;   // şeritte kapak, renkli zeminin üstünde hafif doku
            LedEdges.Visibility = aura ? Visibility.Visible : Visibility.Collapsed;
            BgDim.Opacity = bg == "Cover" ? 1 : aura ? 0.25 : 0;
            _idx = -2;
        }

        /// <summary>Pencereyi verilen monitörde tam ekran yapar.</summary>
        public void MoveToScreen(System.Windows.Forms.Screen screen)
        {
            if (screen == null) return;
            _screen = screen;
            WindowState = WindowState.Normal;
            var b = screen.Bounds;
            Native.PlaceWindow(this, b.Left + 40, b.Top + 40, Math.Min(800, b.Width - 80), Math.Min(600, b.Height - 80));
            WindowState = WindowState.Maximized;
        }

        private static double Frac(double x, FrameworkElement host) => host.ActualWidth > 0 ? Math.Clamp(x / host.ActualWidth, 0, 1) : 0;

        private void SeekPreview(double x)
        {
            var f = Frac(x, SeekHost);
            SeekFill.Width = SeekHost.ActualWidth * f;
            SeekKnob.Margin = new Thickness(SeekHost.ActualWidth * f - 6, 0, 0, 0);
            var t = App.Media.Track;
            if (t != null && t.Duration > TimeSpan.Zero) TElapsed.Text = IslandWindow.Fmt(TimeSpan.FromSeconds(t.Duration.TotalSeconds * f));
        }

        private void SetVol(double v)
        {
            VolumeService.Set(Math.Clamp(v, 0, 1));
            ShowVol(Math.Clamp(v, 0, 1));
        }

        private void ShowVol(double? known = null)
        {
            var v = known ?? VolumeService.Get();
            var muted = VolumeService.IsMuted();
            VolFill.Width = VolHost.ActualWidth * v;
            VolKnob.Margin = new Thickness(VolHost.ActualWidth * v - 6, 0, 0, 0);
            TVol.Text = muted ? "Sessiz" : Math.Round(v * 100) + "%";
            // E74F sessiz, E993/E994/E995/E767 seviyeler
            BtnMute.Content = muted || v <= 0.001 ? "" : v < 0.34 ? "" : v < 0.67 ? "" : "";
        }

        private void OnTrack()
        {
            var t = App.Media.Track;
            TTitle.Text = t?.Title ?? "";
            TArtist.Text = t?.Artist ?? "";
            StarsArtist.Text = Spaced(t?.Artist);
            StarsTitle.Text = Spaced(t?.Title);
            if (t?.Cover != null)
            {
                Cover.Background = new ImageBrush(t.Cover) { Stretch = Stretch.UniformToFill };
                BgCover.Background = new ImageBrush(t.Cover) { Stretch = Stretch.UniformToFill };
            }
            SetTint(t?.Accent ?? Color.FromRgb(0xC8, 0x10, 0x1A));
        }

        /// <summary>Kapağın ana renginden canlı, ortası parlak kenarları koyu bir zemin.</summary>
        private void SetTint(Color c)
        {
            ColorUtil.ToHsv(c.R / 255.0, c.G / 255.0, c.B / 255.0, out var h, out var s, out var v);
            if (s < 0.12) { s = 0; v = Math.Max(v, 0.35); }       // gri kapak: renk uydurma, gri kalsın
            else s = Math.Max(s, 0.75);
            Color Hsv(double sat, double val)
            {
                ColorUtil.FromHsv(h, sat, val, out var r, out var g, out var b);
                return Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
            }
            var brush = new RadialGradientBrush
            {
                Center = new Point(0.55, 0.35), GradientOrigin = new Point(0.55, 0.3),
                RadiusX = 0.9, RadiusY = 0.9
            };
            brush.GradientStops.Add(new GradientStop(Hsv(s, 0.92), 0));
            brush.GradientStops.Add(new GradientStop(Hsv(s, 0.62), 0.55));
            brush.GradientStops.Add(new GradientStop(Hsv(s, 0.22), 1));
            brush.Freeze();
            BgTint.Background = brush;
        }

        private void OnState() => BtnPlay.Content = App.Media.IsPlaying ? "" : "";

        private void BuildLines()
        {
            Lines.Children.Clear();
            _blocks.Clear();
            _idx = -2;
            var l = App.CurrentLyrics;
            NoLyrics.Visibility = Visibility.Collapsed;
            if (l == null)
            {
                NoLyrics.Text = App.Media.HasSession ? "Şarkı sözü aranıyor ya da bulunamadı" : "Şu an bir şey çalmıyor";
                NoLyrics.Visibility = Visibility.Visible;
                BigText.Text = "";
                return;
            }
            IEnumerable<string> texts;
            if (l.Synced) { var list = new List<string>(); foreach (var x in l.Lines) list.Add(x.Text); texts = list; }
            else texts = (l.Plain ?? "").Split('\n');

            foreach (var txt in texts)
            {
                var tb = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(txt) ? "♪" : txt.Trim(),
                    FontSize = 44,
                    FontWeight = FontWeights.Bold,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(140, 14, 140, 14),
                    Opacity = l.Synced ? 0.28 : 0.85,
                    RenderTransformOrigin = new Point(0, 0.5),
                    RenderTransform = new ScaleTransform(1, 1)
                };
                _blocks.Add(tb);
                Lines.Children.Add(tb);
            }
            Lines.Width = ActualWidth;
            if (!l.Synced) { _targetY = 80; BigText.Text = "Bu şarkının senkron sözü yok"; }
        }

        private void OnFrame()
        {
            _t += 0.016;
            var lvl = App.Media.IsPlaying ? App.Audio.Beat : 0;
            // Aura bloblarını ritimle salla
            if (LedEdges.Visibility == Visibility.Visible)
                _led.Tick();

            // Oynatma çubuğu ve ses göstergesi
            var tr0 = App.Media.Track;
            if (!_seeking && tr0 != null)
            {
                var pos0 = App.Media.Position;
                var f = tr0.Duration > TimeSpan.Zero ? Math.Clamp(pos0.TotalSeconds / tr0.Duration.TotalSeconds, 0, 1) : 0;
                SeekFill.Width = SeekHost.ActualWidth * f;
                SeekKnob.Margin = new Thickness(SeekHost.ActualWidth * f - 6, 0, 0, 0);
                TElapsed.Text = IslandWindow.Fmt(pos0);
                TTotal.Text = tr0.Duration > TimeSpan.Zero ? IslandWindow.Fmt(tr0.Duration) : "--:--";
            }
            if (!_volDrag && ++_volTick % 20 == 0) ShowVol(); // klavye tuşlarıyla değişirse de güncellensin

            if (BgCover.Visibility == Visibility.Visible)
            {
                var s = 1.1 + lvl * 0.04;
                BgScale.ScaleX += (s - BgScale.ScaleX) * 0.2; BgScale.ScaleY = BgScale.ScaleX;
            }

            // Saat: satır stilinde sözler üstten aktığı için gizli
            var showClock = App.Settings.LyricsStyle != "Lines";
            ClockPanel.Visibility = showClock ? Visibility.Visible : Visibility.Collapsed;
            if (showClock)
            {
                var now = DateTime.Now;
                ClockText.Text = now.ToString("HH:mm");
                DateText.Text = now.ToString("d MMMM dddd", new System.Globalization.CultureInfo("tr-TR"));
            }

            var l = App.CurrentLyrics;
            if (StarsView.Visibility == Visibility.Visible)
            {
                var tr = App.Media.Track;
                _starLyrics.Update(l, tr?.Key, App.Media.Position + TimeSpan.FromMilliseconds(150),
                    tr?.Accent ?? Colors.White, lvl);
                NoLyrics.Visibility = l == null || !l.Synced ? Visibility.Visible : Visibility.Collapsed;
                if (l != null && !l.Synced) NoLyrics.Text = "Bu şarkının senkron sözü yok";
                return;
            }
            if (l == null) return;
            var pos = App.Media.Position + TimeSpan.FromMilliseconds(200);

            if (l.Synced)
            {
                var idx = l.IndexAt(pos);
                if (idx != _idx)
                {
                    _idx = idx;
                    for (int i = 0; i < _blocks.Count; i++)
                    {
                        var on = i == idx;
                        var dist = Math.Abs(i - idx);
                        _blocks[i].BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1.0 : Math.Max(0.12, 0.38 - dist * 0.05), TimeSpan.FromMilliseconds(350)));
                        var sc = (ScaleTransform)_blocks[i].RenderTransform;
                        var anim = new DoubleAnimation(on ? 1.06 : 1.0, TimeSpan.FromMilliseconds(350)) { EasingFunction = new CubicEase() };
                        sc.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
                        sc.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
                    }
                    if (idx >= 0 && idx < _blocks.Count)
                    {
                        var p = _blocks[idx].TranslatePoint(new Point(0, 0), Lines);
                        _targetY = ActualHeight * 0.42 - p.Y - _blocks[idx].ActualHeight / 2;
                    }
                    else _targetY = ActualHeight * 0.42;
                }
                if (BigText.Visibility == Visibility.Visible) UpdateBigWords(l, pos);
            }
            _scrollY += (_targetY - _scrollY) * 0.12;
            Canvas.SetTop(Lines, _scrollY);
        }

        private int _bigIdx = -2, _bigWords = -1;

        /// <summary>Kelime kelime: satır süresini kelimelere orantılı böler.</summary>
        private void UpdateBigWords(Lyrics l, TimeSpan pos)
        {
            var idx = l.IndexAt(pos);
            if (idx < 0) { if (_bigIdx != idx) { BigText.Text = "♪"; _bigIdx = idx; } return; }
            var line = l.Lines[idx];
            var end = idx + 1 < l.Lines.Count ? l.Lines[idx + 1].Time : line.Time + TimeSpan.FromSeconds(4);
            var dur = Math.Max(0.3, Math.Min((end - line.Time).TotalSeconds, 8) * 0.85);
            var words = (string.IsNullOrWhiteSpace(line.Text) ? "♪" : line.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var frac = Math.Clamp((pos - line.Time).TotalSeconds / dur, 0, 1);
            var shown = Math.Max(1, (int)Math.Ceiling(frac * words.Length));
            if (idx == _bigIdx && shown == _bigWords) return;
            _bigIdx = idx; _bigWords = shown;

            var accent = App.Media.Track?.Accent ?? Colors.White;
            BigText.Inlines.Clear();
            for (int i = 0; i < words.Length; i++)
            {
                var run = new Run((i > 0 ? " " : "") + words[i]);
                if (i < shown - 1) run.Foreground = Brushes.White;
                else if (i == shown - 1) run.Foreground = new SolidColorBrush(Lighten(accent));
                else run.Foreground = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255));
                BigText.Inlines.Add(run);
            }
        }

        private static Color Lighten(Color c) => Color.FromRgb((byte)(c.R + (255 - c.R) * 0.35), (byte)(c.G + (255 - c.G) * 0.35), (byte)(c.B + (255 - c.B) * 0.35));
    }
}
