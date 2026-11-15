using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Lyra
{
    public partial class SettingsWindow : Window
    {
        private readonly App _app;
        private bool _loading = true;

        public SettingsWindow(App app)
        {
            _app = app;
            InitializeComponent();
            try
            {
                using var ico = Tray.MakeIcon();
                var src = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                Logo.Source = src;
                Icon = src;
            }
            catch { }

            var s = App.Settings;
            CbIsland.IsChecked = s.IslandEnabled;
            RbFloating.IsChecked = s.IslandShape != "Classic";
            RbClassic.IsChecked = s.IslandShape == "Classic";
            SlScale.Value = s.IslandScale;
            TbScale.Text = Math.Round(s.IslandScale * 100) + "%";
            CbFullscreen.IsChecked = s.HideInFullscreen;
            CbAllMonitors.IsChecked = s.AllMonitors;
            CbGlow.IsChecked = s.BeatGlowEnabled;
            SlGlow.Value = s.BeatGlowIntensity;
            CbDesktop.IsChecked = s.DesktopEnabled;
            RbTurntable.IsChecked = s.DesktopStyle != "Aura";
            RbAura.IsChecked = s.DesktopStyle == "Aura";
            CbDesktopLyrics.IsChecked = s.DesktopShowLyrics;
            RbLines.IsChecked = s.LyricsStyle == "Lines";
            RbBig.IsChecked = s.LyricsStyle == "BigWords";
            RbStars.IsChecked = s.LyricsStyle == "Stars";
            RbStarsRandom.IsChecked = s.LyricsStyle == "StarsRandom";
            RbBgAura.IsChecked = s.LyricsBackground == "Aura";
            RbBgCover.IsChecked = s.LyricsBackground == "Cover";
            RbBgBlack.IsChecked = s.LyricsBackground == "Black";
            CbWeather.IsChecked = s.WeatherEnabled;
            TbCity.Text = s.City;
            CbStartup.IsChecked = s.StartWithWindows;
            if (App.Weather != null) TbCityStatus.Text = "✓ " + App.Weather.City;
            _loading = false;

            RoutedEventHandler apply = (o, e) => Apply();
            foreach (var cb in new[] { CbIsland, CbAllMonitors, CbFullscreen, CbGlow, CbDesktop, CbDesktopLyrics, CbWeather, CbStartup })
            { cb.Checked += apply; cb.Unchecked += apply; }
            foreach (var rb in new[] { RbFloating, RbClassic, RbTurntable, RbAura, RbLines, RbBig, RbStars, RbBgAura, RbBgCover, RbBgBlack })
                rb.Checked += apply;
            SlScale.ValueChanged += (o, e) => { TbScale.Text = Math.Round(SlScale.Value * 100) + "%"; Apply(); };
            SlGlow.ValueChanged += (o, e) => Apply();
            BtnCity.Click += async (o, e) =>
            {
                App.Settings.City = TbCity.Text.Trim();
                App.Settings.Save();
                TbCityStatus.Text = "…";
                await App.RefreshWeather();
                TbCityStatus.Text = App.Weather != null ? "✓ " + App.Weather.City : "Bulunamadı";
            };
            TbCity.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Enter) BtnCity.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); };
            BtnOpenLyrics.Click += (o, e) => _app.ShowLyrics(System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle));
        }

        private void Apply()
        {
            if (_loading) return;
            var s = App.Settings;
            var weatherBefore = s.WeatherEnabled;
            s.IslandEnabled = CbIsland.IsChecked == true;
            s.IslandShape = RbClassic.IsChecked == true ? "Classic" : "Floating";
            s.IslandScale = SlScale.Value;
            s.HideInFullscreen = CbFullscreen.IsChecked == true;
            s.AllMonitors = CbAllMonitors.IsChecked == true;
            s.BeatGlowEnabled = CbGlow.IsChecked == true;
            s.BeatGlowIntensity = SlGlow.Value;
            s.DesktopEnabled = CbDesktop.IsChecked == true;
            s.DesktopStyle = RbAura.IsChecked == true ? "Aura" : "Turntable";
            s.DesktopShowLyrics = CbDesktopLyrics.IsChecked == true;
            s.LyricsStyle = RbBig.IsChecked == true ? "BigWords" : RbStars.IsChecked == true ? "Stars" : RbStarsRandom.IsChecked == true ? "StarsRandom" : "Lines";
            s.LyricsBackground = RbBgCover.IsChecked == true ? "Cover" : RbBgBlack.IsChecked == true ? "Black" : "Aura";
            s.WeatherEnabled = CbWeather.IsChecked == true;
            s.StartWithWindows = CbStartup.IsChecked == true;
            _app.SaveAndApply();
            if (weatherBefore != s.WeatherEnabled) _ = App.RefreshWeather();
        }
    }
}
