using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace Lyra
{
    public partial class App : Application
    {
        public static AppSettings Settings;
        public static MediaService Media;
        public static AudioLevelService Audio;
        public static Lyrics CurrentLyrics;
        public static WeatherInfo Weather;

        /// <summary>Her karede (~60 fps) tetiklenir.</summary>
        public static event Action Frame;
        public static event Action LyricsChanged;
        public static event Action WeatherChanged;
        public static event Action SettingsChanged;
        /// <summary>Tam ekran uygulama açılınca/kapanınca tetiklenir.</summary>
        public static event Action FullscreenChanged;
        /// <summary>Tam ekran oyun/video olan monitörler.</summary>
        private static System.Collections.Generic.List<System.Drawing.Rectangle> _fullscreen = new();
        /// <summary>Tam ekran söz penceresi açık mı?</summary>
        public static bool LyricsOpen { get; private set; }

        private static Mutex _mutex;
        private readonly System.Collections.Generic.List<IslandWindow> _islands = new();
        private string _islandSig;

        /// <summary>Adanın/ışığın gösterileceği monitörler (ayara göre hepsi ya da sadece ana monitör).</summary>
        public static System.Collections.Generic.List<System.Windows.Forms.Screen> Screens()
        {
            var list = new System.Collections.Generic.List<System.Windows.Forms.Screen>();
            foreach (var sc in System.Windows.Forms.Screen.AllScreens)
                if (Settings.AllMonitors || sc.Primary) list.Add(sc);
            return list;
        }

        /// <summary>Bu monitörde tam ekran bir uygulama (oyun/video) açık mı?</summary>
        /// <summary>
        /// Bu monitörde ada ve ışık gizlensin mi? Monitörde oyun/tam ekran video varsa, ya da tam ekran
        /// söz penceresi açıksa (o zaman tüm monitörlerde söner; sözler zaten kendi ışığını gösteriyor).
        /// </summary>
        public static bool IsFullscreenOn(System.Windows.Forms.Screen sc)
            => LyricsOpen || (Settings.HideInFullscreen && _fullscreen.Contains(sc.Bounds));
        private GlowController _glow;
        private DesktopWindow _desktop;
        private LyricsWindow _lyricsWin;
        private SettingsWindow _settingsWin;
        private Tray _tray;
        private string _lyricsKey;

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            if (e.Args.Length == 2 && e.Args[0] == "--frametest") { FrameTest(e.Args[1]); return; }
            if (e.Args.Length == 2 && e.Args[0] == "--startest") { StarTest(e.Args[1]); return; }
            if (e.Args.Length == 2 && e.Args[0] == "--voltest")
            {
                // Geliştirme testi: çalan uygulamayı ve sesini dosyaya yazar
                Settings = AppSettings.Load();
                Media = new MediaService();
                try { await Media.InitAsync(); } catch { }
                await System.Threading.Tasks.Task.Delay(1500);
                System.IO.File.WriteAllText(e.Args[1], "app=" + Media.Track?.AppId + " title=" + Media.Track?.Title + " vol=" + VolumeService.Get() + " mute=" + VolumeService.IsMuted());
                Shutdown(); return;
            }
            _mutex = new Mutex(true, "Lyra.SingleInstance.Mutex", out var isNew);
            if (!isNew)
            {
                MessageBox.Show("Lyra zaten çalışıyor. Sağ alttaki tepsi simgesine bakın.", "Lyra");
                Shutdown();
                return;
            }

            DispatcherUnhandledException += (s, ex) => { ex.Handled = true; };

            Settings = AppSettings.Load();
            Media = new MediaService();
            Audio = new AudioLevelService();
            Audio.Start();

            // Kare döngüsü: her zaman ~60 fps (kullanıcı oyun sırasında da 60 istedi).
            var frame = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
            frame.Tick += (s, a) => { Audio.Tick(); Frame?.Invoke(); };
            frame.Start();

            Media.TrackChanged += OnTrackChanged;
            Media.StateChanged += () => { if (Media.Track != null && Media.Track.Duration > TimeSpan.Zero && CurrentLyrics == null) OnTrackChanged(); };

            _tray = new Tray(this);
            ApplySettings();

            try { await Media.InitAsync(); } catch { }

            var weatherTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
            weatherTimer.Tick += (s, a) => _ = RefreshWeather();
            weatherTimer.Start();
            _ = RefreshWeather();

            var fsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            string fsKey = "";
            fsTimer.Tick += (s, a) =>
            {
                var list = Settings.HideInFullscreen ? Native.FullscreenMonitors() : new System.Collections.Generic.List<System.Drawing.Rectangle>();
                var lyr = _lyricsWin != null;
                var key = lyr + "|" + string.Join(";", list);
                if (key == fsKey) return;
                fsKey = key;
                _fullscreen = list;
                LyricsOpen = lyr;
                FullscreenChanged?.Invoke();
            };
            fsTimer.Start();

            // Monitör takılınca/çıkarılınca ya da çözünürlük değişince adaları yeniden kur
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, a) =>
                Dispatcher.BeginInvoke(new Action(() => { _islandSig = null; ApplySettings(); }), DispatcherPriority.Background);

            if (!System.IO.File.Exists(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Lyra", "settings.json")))
            {
                Settings.Save();
                _tray.ShowBalloon("Lyra çalışıyor", "Ekranın üstündeki adaya gelin. Ayarlar için sağ alttaki plak simgesine sağ tıklayın.");
            }
        }

        /// <summary>Geliştirme testi: dönen şeridi ekrana açmadan bir PNG'ye çizer.</summary>
        private async void FrameTest(string outPath)
        {
            var host = new System.Windows.Controls.Grid { Width = 800, Height = 450, Background = new System.Windows.Media.RadialGradientBrush(System.Windows.Media.Color.FromRgb(235, 20, 30), System.Windows.Media.Color.FromRgb(60, 4, 8)) };
            var canvas = new System.Windows.Controls.Canvas();
            host.Children.Add(canvas);
            var fr = new FrameRunner(canvas);
            host.Measure(new Size(800, 450)); host.Arrange(new Rect(0, 0, 800, 450)); host.UpdateLayout();
            for (int i = 0; i < 120; i++) { fr.Tick(); await System.Threading.Tasks.Task.Delay(16); }
            host.UpdateLayout();
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(800, 450, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            rtb.Render(host);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using (var fs = System.IO.File.Create(outPath)) enc.Save(fs);
            Shutdown();
        }

        /// <summary>Geliştirme testi: tüm takımyıldızları bir ızgarada PNG'ye çizer.</summary>
        private void StarTest(string outPath)
        {
            const int cw = 640, ch = 360, cols = 4;
            var all = Constellation.All;
            int rows = (all.Length + cols - 1) / cols;
            var host = new System.Windows.Controls.Canvas { Width = cw * cols, Height = ch * rows, Background = System.Windows.Media.Brushes.Black };
            for (int n = 0; n < all.Length; n++)
            {
                var c = all[n];
                double ox = n % cols * cw, oy = n / cols * ch;
                // Fit söz alanını (yüksekliğin %30-%76'sı) kullanır; hücreye göre kaydır
                var pts = StarLyrics.Fit(c.Project(), cw, ch, null);
                foreach (var (a2, b2) in c.Edges)
                    host.Children.Add(new System.Windows.Shapes.Line { X1 = ox + pts[a2].X, Y1 = oy + pts[a2].Y - ch * 0.2, X2 = ox + pts[b2].X, Y2 = oy + pts[b2].Y - ch * 0.2, Stroke = System.Windows.Media.Brushes.Gray, StrokeThickness = 1 });
                for (int i = 0; i < pts.Length; i++)
                {
                    var r = Math.Clamp(6 - c.Stars[i].mag, 1.5, 6);
                    var el = new System.Windows.Shapes.Ellipse { Width = r * 2, Height = r * 2, Fill = System.Windows.Media.Brushes.White };
                    System.Windows.Controls.Canvas.SetLeft(el, ox + pts[i].X - r); System.Windows.Controls.Canvas.SetTop(el, oy + pts[i].Y - ch * 0.2 - r);
                    host.Children.Add(el);
                }
                var tb = new System.Windows.Controls.TextBlock { Text = c.Name, Foreground = System.Windows.Media.Brushes.White, FontSize = 14 };
                System.Windows.Controls.Canvas.SetLeft(tb, ox + 8); System.Windows.Controls.Canvas.SetTop(tb, oy + 6);
                host.Children.Add(tb);
            }
            host.Measure(new Size(host.Width, host.Height)); host.Arrange(new Rect(0, 0, host.Width, host.Height)); host.UpdateLayout();
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)host.Width, (int)host.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            rtb.Render(host);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using (var fs = System.IO.File.Create(outPath)) enc.Save(fs);
            Shutdown();
        }

        private async void OnTrackChanged()
        {
            var t = Media.Track;
            var key = t?.Key;
            // Süre henüz gelmediyse biraz bekle (LRCLIB süreyle daha iyi eşleşir).
            if (key == _lyricsKey) return;
            _lyricsKey = key;
            CurrentLyrics = null;
            LyricsChanged?.Invoke();
            if (t == null) return;
            if (t.Duration == TimeSpan.Zero) await System.Threading.Tasks.Task.Delay(700);
            if (Media.Track?.Key != key) return;
            var l = await LyricsService.GetAsync(Media.Track);
            if (Media.Track?.Key != key) return;
            CurrentLyrics = l;
            LyricsChanged?.Invoke();
        }

        public static async System.Threading.Tasks.Task RefreshWeather()
        {
            if (!Settings.WeatherEnabled) { Weather = null; WeatherChanged?.Invoke(); return; }
            var w = await WeatherService.GetAsync(Settings.City);
            if (w != null) Weather = w;
            WeatherChanged?.Invoke();
        }

        public void ApplySettings()
        {
            var s = Settings;
            var screens = Screens();
            var sig = string.Join(";", screens.ConvertAll(x => x.DeviceName + x.Bounds));
            if (!s.IslandEnabled || sig != _islandSig)
            {
                foreach (var w in _islands) w.Close();
                _islands.Clear();
            }
            if (s.IslandEnabled)
            {
                if (_islands.Count == 0)
                {
                    _islandSig = sig;
                    foreach (var scr in screens)
                    {
                        var w = new IslandWindow(this, scr);
                        _islands.Add(w);
                        w.ApplySettings();
                        w.Show();
                    }
                }
                else foreach (var w in _islands) w.ApplySettings();
            }

            if (s.BeatGlowEnabled)
            {
                _glow ??= new GlowController();
                _glow.Show();
            }
            else _glow?.Hide();

            if (s.DesktopEnabled)
            {
                if (_desktop == null) { _desktop = new DesktopWindow(); _desktop.Show(); }
                _desktop.ApplySettings();
            }
            else if (_desktop != null) { _desktop.Close(); _desktop = null; }

            AppSettings.ApplyStartup(s.StartWithWindows);
            _tray?.Sync();
            SettingsChanged?.Invoke();
        }

        public void SaveAndApply()
        {
            Settings.Save();
            ApplySettings();
        }

        /// <summary>Fare imlecinin bulunduğu monitör (tepsi menüsünden açılanlar için).</summary>
        public static System.Windows.Forms.Screen CursorScreen()
            => System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position);

        /// <summary>Tam ekran sözleri verilen monitörde açar (zaten açıksa oraya taşır).</summary>
        public void ShowLyrics(System.Windows.Forms.Screen screen = null)
        {
            screen ??= CursorScreen();
            if (_lyricsWin == null)
            {
                _lyricsWin = new LyricsWindow(screen);
                _lyricsWin.Closed += (s, e) => { _lyricsWin = null; LyricsOpen = false; FullscreenChanged?.Invoke(); };
                _lyricsWin.Show();
                LyricsOpen = true;
                FullscreenChanged?.Invoke();
            }
            else _lyricsWin.MoveToScreen(screen);
            _lyricsWin.Activate();
        }

        public void ShowSettings(System.Windows.Forms.Screen screen = null)
        {
            screen ??= CursorScreen();
            if (_settingsWin == null)
            {
                _settingsWin = new SettingsWindow(this);
                _settingsWin.Closed += (s, e) => _settingsWin = null;
                _settingsWin.Show();
            }
            if (_settingsWin.WindowState == WindowState.Minimized) _settingsWin.WindowState = WindowState.Normal;
            Native.CenterOnScreen(_settingsWin, screen);
            _settingsWin.Activate();
        }

        public void ToggleDesktop(System.Windows.Forms.Screen screen = null)
        {
            Settings.DesktopEnabled = !Settings.DesktopEnabled;
            if (Settings.DesktopEnabled)
            {
                // Kaydedilmiş yer bu monitörde değilse plağı tıklanan monitörün köşesine koy
                DesktopTargetScreen = screen ?? CursorScreen();
            }
            SaveAndApply();
        }

        /// <summary>Masaüstü plağı yeni açılırken konacağı monitör.</summary>
        public static System.Windows.Forms.Screen DesktopTargetScreen;

        public void Quit()
        {
            try { Audio?.Dispose(); } catch { }
            try { _tray?.Dispose(); } catch { }
            try { _glow?.Close(); } catch { }
            Shutdown();
        }
    }
}
