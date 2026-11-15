using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Lyra
{
    /// <summary>Masaüstünde duran pikap / aura kapak widget'ı.</summary>
    public partial class DesktopWindow : Window
    {
        private double _armAngle = -12;
        private int _lastIdx = -2;

        public DesktopWindow()
        {
            InitializeComponent();
            DrawGrooves();

            SourceInitialized += (s, e) => Native.AddExStyle(this, Native.WS_EX_TOOLWINDOW);
            Loaded += (s, e) => Native.SendToBottom(this);
            Activated += (s, e) => Native.SendToBottom(this);

            MouseLeftButtonDown += (s, e) =>
            {
                try { DragMove(); } catch { }
                // Konumu piksel olarak sakla (farklı ölçekli monitörlerde de doğru kalsın)
                if (Native.GetWindowRect(Native.Handle(this), out var r))
                {
                    App.Settings.DesktopLeft = r.Left;
                    App.Settings.DesktopTop = r.Top;
                }
                App.Settings.Save();
                Native.SendToBottom(this);
            };
            MouseDoubleClick += (s, e) => App.Media.PlayPause();

            MiTurntable.Click += (s, e) => SetStyle("Turntable");
            MiAura.Click += (s, e) => SetStyle("Aura");
            MiLyrics.Click += (s, e) => { App.Settings.DesktopShowLyrics = MiLyrics.IsChecked; App.Settings.Save(); ApplySettings(); };
            MiClose.Click += (s, e) => ((App)Application.Current).ToggleDesktop();

            App.Media.TrackChanged += OnTrack;
            App.Frame += OnFrame;
            App.LyricsChanged += OnLyrics;
            Closed += (s, e) =>
            {
                App.Media.TrackChanged -= OnTrack;
                App.Frame -= OnFrame;
                App.LyricsChanged -= OnLyrics;
            };

            Loaded += (s, e) => PlaceInitially();
            OnTrack();
        }

        /// <summary>Kaydedilmiş yere koyar; yoksa ya da plak başka monitörden açıldıysa o monitörün sağ alt köşesine.</summary>
        private void PlaceInitially()
        {
            var target = App.DesktopTargetScreen;
            App.DesktopTargetScreen = null;
            var x = App.Settings.DesktopLeft; var y = App.Settings.DesktopTop;
            System.Windows.Forms.Screen savedOn = null;
            if (!double.IsNaN(x) && !double.IsNaN(y))
                foreach (var sc in System.Windows.Forms.Screen.AllScreens)
                    if (sc.WorkingArea.Contains((int)x + 50, (int)y + 50)) { savedOn = sc; break; }

            if (savedOn != null && (target == null || target.DeviceName == savedOn.DeviceName))
            {
                Native.PlaceWindow(this, (int)x, (int)y, (int)(Width * Native.MonitorScale(savedOn.Bounds)), (int)(Height * Native.MonitorScale(savedOn.Bounds)));
                return;
            }
            var scr = target ?? System.Windows.Forms.Screen.PrimaryScreen;
            var k = Native.MonitorScale(scr.Bounds);
            int w = (int)(Width * k), h = (int)(Height * k);
            var wa = scr.WorkingArea;
            Native.PlaceWindow(this, wa.Right - w - (int)(40 * k), wa.Bottom - h - (int)(30 * k), w, h);
        }

        private void OnLyrics() { _lastIdx = -2; TLyric.Text = ""; }

        private void SetStyle(string s)
        {
            App.Settings.DesktopStyle = s;
            App.Settings.Save();
            ApplySettings();
        }

        public void ApplySettings()
        {
            var aura = App.Settings.DesktopStyle == "Aura";
            TurntableView.Visibility = aura ? Visibility.Collapsed : Visibility.Visible;
            AuraView.Visibility = aura ? Visibility.Visible : Visibility.Collapsed;
            MiTurntable.IsChecked = !aura;
            MiAura.IsChecked = aura;
            MiLyrics.IsChecked = App.Settings.DesktopShowLyrics;
            TLyric.Visibility = App.Settings.DesktopShowLyrics ? Visibility.Visible : Visibility.Collapsed;
        }

        private void DrawGrooves()
        {
            for (double r = 70; r < 158; r += 5)
            {
                var e = new Ellipse
                {
                    Width = r * 2, Height = r * 2,
                    Stroke = new SolidColorBrush(Color.FromArgb((byte)(r % 15 == 0 ? 26 : 14), 255, 255, 255)),
                    StrokeThickness = 0.8
                };
                System.Windows.Controls.Canvas.SetLeft(e, 160 - r);
                System.Windows.Controls.Canvas.SetTop(e, 160 - r);
                Grooves.Children.Add(e);
            }
        }

        private void OnTrack()
        {
            var t = App.Media.Track;
            if (t == null || !App.Media.HasSession)
            {
                TTitle.Text = "Lyra";
                TArtist.Text = "Bir şey çalmaya başlayın";
                Label.Fill = new SolidColorBrush(Color.FromRgb(0xE8, 0x5D, 0x3F));
                AuraCover.Background = new SolidColorBrush(Color.FromRgb(0x22, 0x22, 0x22));
                AuraGlow.Background = Brushes.Transparent;
                return;
            }
            TTitle.Text = t.Title;
            TArtist.Text = t.Artist;
            if (t.Cover != null)
            {
                Label.Fill = new ImageBrush(t.Cover) { Stretch = Stretch.UniformToFill };
                AuraCover.Background = new ImageBrush(t.Cover) { Stretch = Stretch.UniformToFill };
                AuraGlow.Background = new ImageBrush(t.Cover) { Stretch = Stretch.UniformToFill };
            }
            else
            {
                Label.Fill = new SolidColorBrush(t.Accent);
                AuraCover.Background = new SolidColorBrush(t.Accent);
                AuraGlow.Background = new SolidColorBrush(t.Accent);
            }
        }

        private void OnFrame()
        {
            var playing = App.Media.IsPlaying;
            if (TurntableView.Visibility == Visibility.Visible)
            {
                if (playing) RecordSpin.Angle = (RecordSpin.Angle + 1.6) % 360;
                // Ton kolu: çalarken plağın üzerine gelir
                var target = playing ? 8.0 : -12.0;
                _armAngle += (target - _armAngle) * 0.06;
                ArmRot.Angle = _armAngle;
            }
            else
            {
                var s = 1.0 + (playing ? App.Audio.Beat * 0.08 + App.Audio.Level * 0.04 : 0);
                AuraScale.ScaleX += (s - AuraScale.ScaleX) * 0.3;
                AuraScale.ScaleY = AuraScale.ScaleX;
            }

            if (App.Settings.DesktopShowLyrics)
            {
                var l = App.CurrentLyrics;
                if (l != null && l.Synced)
                {
                    var idx = l.IndexAt(App.Media.Position + TimeSpan.FromMilliseconds(250));
                    if (idx != _lastIdx)
                    {
                        _lastIdx = idx;
                        TLyric.Text = idx >= 0 ? l.Lines[idx].Text : "";
                        TLyric.Opacity = 0;
                        TLyric.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(300)));
                    }
                }
            }
        }
    }
}
