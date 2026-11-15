using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace Lyra
{
    public class TrackInfo
    {
        public string Title = "";
        public string Artist = "";
        public string Album = "";
        public string AppId = "";
        public BitmapSource Cover;
        public Color Accent = Color.FromRgb(0xE8, 0x5D, 0x3F);
        public Color Accent2 = Color.FromRgb(0xB0, 0x3A, 0x5A);
        public System.Collections.Generic.List<Color> Palette = new System.Collections.Generic.List<Color> { Color.FromRgb(0xE8, 0x5D, 0x3F), Color.FromRgb(0xB0, 0x3A, 0x5A) };
        public TimeSpan Duration;
        public string Key => Title + "|" + Artist;
    }

    /// <summary>Windows'un medya oturumlarını (Spotify, tarayıcı, Apple Music vb.) izler.</summary>
    public class MediaService
    {
        private GlobalSystemMediaTransportControlsSessionManager _mgr;
        private GlobalSystemMediaTransportControlsSession _session;

        public TrackInfo Track { get; private set; }
        public bool IsPlaying { get; private set; }
        public bool HasSession => _session != null && Track != null && !string.IsNullOrEmpty(Track.Title);

        private TimeSpan _pos;
        private DateTime _posStamp = DateTime.UtcNow;
        /// <summary>Son okunan zaman çizelgesi (konum + damga). Aynısı tekrar gelirse yeni bilgi yoktur.</summary>
        private (TimeSpan pos, DateTimeOffset stamp, TimeSpan end) _lastTl;
        /// <summary>Şarkı değiştiği anki (önceki şarkıya ait) zaman çizelgesi; uygulama yenisini gönderene kadar yok sayılır.</summary>
        private (TimeSpan pos, DateTimeOffset stamp, TimeSpan end)? _staleTl;
        private System.Windows.Threading.DispatcherTimer _poll;

        public event Action TrackChanged;
        public event Action StateChanged;

        public TimeSpan Position
        {
            get
            {
                var p = _pos;
                if (IsPlaying) p += DateTime.UtcNow - _posStamp;
                if (Track != null && Track.Duration > TimeSpan.Zero && p > Track.Duration) p = Track.Duration;
                return p < TimeSpan.Zero ? TimeSpan.Zero : p;
            }
        }

        public async Task InitAsync()
        {
            _mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _mgr.CurrentSessionChanged += (s, e) => Ui(() => _ = AttachAsync());
            _mgr.SessionsChanged += (s, e) => Ui(() => _ = AttachAsync());
            await AttachAsync();
            // Bazı uygulamalar konum değişikliğini olay olarak göndermiyor ya da geç gönderiyor; saniyede iki kez kendimiz bakalım.
            _poll = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _poll.Tick += (s, e) => RefreshTimeline();
            _poll.Start();
        }

        private static void Ui(Action a) => Application.Current?.Dispatcher.BeginInvoke(a);

        private GlobalSystemMediaTransportControlsSession PickSession()
        {
            var cur = _mgr.GetCurrentSession();
            try
            {
                // Çalan bir oturum varsa onu tercih et.
                foreach (var s in _mgr.GetSessions())
                {
                    var pb = s.GetPlaybackInfo();
                    if (pb != null && pb.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                        return s;
                }
            }
            catch { }
            return cur;
        }

        private async Task AttachAsync()
        {
            var s = PickSession();
            if (!ReferenceEquals(s, _session))
            {
                if (_session != null)
                {
                    _session.MediaPropertiesChanged -= OnProps;
                    _session.PlaybackInfoChanged -= OnPlayback;
                    _session.TimelinePropertiesChanged -= OnTimeline;
                }
                _session = s;
                if (_session != null)
                {
                    _session.MediaPropertiesChanged += OnProps;
                    _session.PlaybackInfoChanged += OnPlayback;
                    _session.TimelinePropertiesChanged += OnTimeline;
                }
            }
            if (_session == null)
            {
                Track = null; IsPlaying = false;
                TrackChanged?.Invoke(); StateChanged?.Invoke();
                return;
            }
            await RefreshPropsAsync();
            RefreshPlayback();
            RefreshTimeline();
        }

        private void OnProps(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs e) => Ui(() => _ = RefreshPropsAsync());
        private void OnPlayback(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e) => Ui(() => { RefreshPlayback(); _ = AttachIfBetterAsync(); });
        private void OnTimeline(GlobalSystemMediaTransportControlsSession s, TimelinePropertiesChangedEventArgs e) => Ui(RefreshTimeline);

        private async Task AttachIfBetterAsync()
        {
            if (!IsPlaying) await AttachAsync();
        }

        private async Task RefreshPropsAsync()
        {
            var s = _session;
            if (s == null) return;
            try
            {
                var p = await s.TryGetMediaPropertiesAsync();
                if (p == null) return;
                var t = new TrackInfo
                {
                    Title = p.Title ?? "",
                    Artist = string.IsNullOrEmpty(p.Artist) ? (p.AlbumArtist ?? "") : p.Artist,
                    Album = p.AlbumTitle ?? "",
                    AppId = s.SourceAppUserModelId ?? ""
                };
                if (Track != null && Track.Key == t.Key && Track.Cover != null && p.Thumbnail == null)
                {
                    t.Cover = Track.Cover; t.Accent = Track.Accent; t.Accent2 = Track.Accent2; t.Palette = Track.Palette;
                }
                if (p.Thumbnail != null)
                {
                    try
                    {
                        using var ras = await p.Thumbnail.OpenReadAsync();
                        using var stream = ras.AsStreamForRead();
                        var ms = new MemoryStream();
                        await stream.CopyToAsync(ms);
                        ms.Position = 0;
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.StreamSource = ms;
                        bmp.EndInit();
                        bmp.Freeze();
                        t.Cover = bmp;
                        t.Palette = ColorUtil.ExtractPalette(bmp);
                        t.Accent = t.Palette[0];
                        t.Accent2 = t.Palette.Count > 1 ? t.Palette[1] : t.Palette[0];
                    }
                    catch { }
                }
                if (Track != null) t.Duration = Track.Key == t.Key ? Track.Duration : TimeSpan.Zero;
                if (!ReferenceEquals(s, _session)) return;
                if (Track == null || Track.Key != t.Key)
                {
                    // Yeni şarkı baştan başlar. Eldeki zaman çizelgesi henüz önceki şarkıya ait olabilir:
                    // değişene kadar yok say, yoksa sözler önceki şarkının konumundan (çok erken) akar.
                    // (Bazı uygulamalar yeni şarkının zaman çizelgesini başlıktan önce gönderir: konum ~0 ise o yenidir, kullan.)
                    if (_lastTl.pos > TimeSpan.FromSeconds(3) || DateTimeOffset.UtcNow - _lastTl.stamp > TimeSpan.FromSeconds(10))
                    {
                        _pos = TimeSpan.Zero; _posStamp = DateTime.UtcNow;
                        _staleTl = _lastTl;
                    }
                }
                Track = t;
                RefreshTimeline();
                TrackChanged?.Invoke();
            }
            catch { }
        }

        private void RefreshPlayback()
        {
            if (_session == null) return;
            try
            {
                var pb = _session.GetPlaybackInfo();
                var playing = pb?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                if (playing != IsPlaying)
                {
                    _pos = Position; _posStamp = DateTime.UtcNow;
                    IsPlaying = playing;
                }
                StateChanged?.Invoke();
            }
            catch { }
        }

        private void RefreshTimeline()
        {
            if (_session == null) return;
            try
            {
                var tl = _session.GetTimelineProperties();
                if (tl == null) return;
                var snap = (tl.Position, tl.LastUpdatedTime, tl.EndTime);
                if (snap == _lastTl) return;          // yeni bilgi yok: kendi saatimizle ilerlemeye devam
                _lastTl = snap;
                if (_staleTl.HasValue && snap == _staleTl.Value) return;
                _staleTl = null;

                if (Track != null)
                {
                    var d = tl.EndTime - tl.StartTime;
                    if (d > TimeSpan.Zero) Track.Duration = d;
                }
                var stamp = tl.LastUpdatedTime.UtcDateTime;
                // Bazı uygulamalar damgayı güncellemiyor; geçersizse ya da çok eskiyse şu anı kullan.
                if (stamp > DateTime.UtcNow.AddSeconds(1) || DateTime.UtcNow - stamp > TimeSpan.FromMinutes(10) || stamp.Year < 2000)
                    stamp = DateTime.UtcNow;
                if (stamp > DateTime.UtcNow) stamp = DateTime.UtcNow;
                _pos = tl.Position;
                _posStamp = stamp;
                StateChanged?.Invoke();
            }
            catch { }
        }

        public async void PlayPause() { try { if (_session != null) await _session.TryTogglePlayPauseAsync(); } catch { } }
        public async void Next() { try { if (_session != null) await _session.TrySkipNextAsync(); } catch { } }
        public async void Previous() { try { if (_session != null) await _session.TrySkipPreviousAsync(); } catch { } }
        public async void Seek(TimeSpan t)
        {
            try
            {
                if (_session == null) return;
                if (await _session.TryChangePlaybackPositionAsync(t.Ticks))
                {
                    _pos = t; _posStamp = DateTime.UtcNow;
                }
            }
            catch { }
        }

        public string SourceName
        {
            get
            {
                var id = Track?.AppId?.ToLowerInvariant() ?? "";
                if (id.Contains("spotify")) return "Spotify";
                if (id.Contains("applemusic") || id.Contains("apple")) return "Apple Music";
                if (id.Contains("chrome")) return "Chrome";
                if (id.Contains("msedge")) return "Edge";
                if (id.Contains("firefox")) return "Firefox";
                if (id.Contains("opera")) return "Opera";
                if (id.Contains("zunemusic") || id.Contains("media")) return "Medya Oynatıcı";
                return "";
            }
        }
    }
}
