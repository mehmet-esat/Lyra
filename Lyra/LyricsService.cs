using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Lyra
{
    public class LyricLine
    {
        public TimeSpan Time;
        public string Text;
    }

    public class Lyrics
    {
        public List<LyricLine> Lines = new List<LyricLine>();
        public bool Synced;
        public string Plain;

        public int IndexAt(TimeSpan t)
        {
            if (!Synced || Lines.Count == 0) return -1;
            int lo = 0, hi = Lines.Count - 1, ans = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (Lines[mid].Time <= t) { ans = mid; lo = mid + 1; } else hi = mid - 1;
            }
            return ans;
        }
    }

    /// <summary>Şarkı sözlerini LRCLIB'den (ücretsiz, hesapsız) getirir.</summary>
    public static class LyricsService
    {
        private static readonly HttpClient Http = CreateClient();
        private static readonly Dictionary<string, Lyrics> Cache = new Dictionary<string, Lyrics>();

        private static HttpClient CreateClient()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("Lyra/1.0 (Windows)");
            return c;
        }

        public static async Task<Lyrics> GetAsync(TrackInfo t)
        {
            if (t == null || string.IsNullOrWhiteSpace(t.Title)) return null;
            if (Cache.TryGetValue(t.Key, out var cached)) return cached;

            var (artist, title) = Clean(t.Artist, t.Title);
            Lyrics result = null;
            try
            {
                var url = $"https://lrclib.net/api/get?artist_name={Uri.EscapeDataString(artist)}&track_name={Uri.EscapeDataString(title)}";
                if (!string.IsNullOrEmpty(t.Album)) url += "&album_name=" + Uri.EscapeDataString(t.Album);
                if (t.Duration > TimeSpan.Zero) url += "&duration=" + (int)Math.Round(t.Duration.TotalSeconds);
                result = await TryGet(url, single: true);
                if (result == null)
                {
                    url = $"https://lrclib.net/api/search?track_name={Uri.EscapeDataString(title)}&artist_name={Uri.EscapeDataString(artist)}";
                    result = await TryGet(url, single: false, t.Duration);
                }
                if (result == null)
                {
                    url = $"https://lrclib.net/api/search?q={Uri.EscapeDataString(artist + " " + title)}";
                    result = await TryGet(url, single: false, t.Duration);
                }
            }
            catch { }
            Cache[t.Key] = result;
            return result;
        }

        private static async Task<Lyrics> TryGet(string url, bool single, TimeSpan dur = default)
        {
            using var resp = await Http.GetAsync(url);
            if (!resp.IsSuccessStatusCode) return null;
            var json = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            if (single) return FromElement(doc.RootElement);

            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
            Lyrics bestPlain = null;
            JsonElement? best = null;
            double bestDiff = double.MaxValue;
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var synced = el.TryGetProperty("syncedLyrics", out var s) && s.ValueKind == JsonValueKind.String;
                double d = el.TryGetProperty("duration", out var de) && de.ValueKind == JsonValueKind.Number ? de.GetDouble() : 0;
                double diff = dur > TimeSpan.Zero ? Math.Abs(d - dur.TotalSeconds) : 0;
                if (synced && diff < bestDiff && diff < 8) { best = el; bestDiff = diff; }
                if (bestPlain == null && !synced) bestPlain = FromElement(el);
            }
            return best.HasValue ? FromElement(best.Value) : bestPlain;
        }

        private static Lyrics FromElement(JsonElement el)
        {
            if (el.TryGetProperty("instrumental", out var ins) && ins.ValueKind == JsonValueKind.True)
                return new Lyrics { Plain = "♪ Enstrümantal ♪" };
            if (el.TryGetProperty("syncedLyrics", out var s) && s.ValueKind == JsonValueKind.String)
            {
                var l = ParseLrc(s.GetString());
                if (l.Lines.Count > 0) return l;
            }
            if (el.TryGetProperty("plainLyrics", out var p) && p.ValueKind == JsonValueKind.String)
                return new Lyrics { Plain = p.GetString() };
            return null;
        }

        private static readonly Regex LrcTag = new Regex(@"\[(\d+):(\d+(?:[.:]\d+)?)\]");

        public static Lyrics ParseLrc(string lrc)
        {
            var res = new Lyrics { Synced = true };
            foreach (var raw in lrc.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                var ms = LrcTag.Matches(line);
                if (ms.Count == 0) continue;
                var text = LrcTag.Replace(line, "").Trim();
                foreach (Match m in ms)
                {
                    var min = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    var sec = double.Parse(m.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture);
                    res.Lines.Add(new LyricLine { Time = TimeSpan.FromSeconds(min * 60 + sec), Text = text });
                }
            }
            res.Lines.Sort((a, b) => a.Time.CompareTo(b.Time));
            return res;
        }

        private static readonly Regex Junk = new Regex(
            @"\s*[\(\[](official|lyric|lyrics|audio|video|music video|mv|hd|4k|visualizer|remaster|remastered|live|explicit|clean|prod\.?|feat\.?|ft\.?)[^\)\]]*[\)\]]",
            RegexOptions.IgnoreCase);
        private static readonly Regex Remaster = new Regex(@"\s+-\s+(\d{4}\s+)?remaster(ed)?.*$", RegexOptions.IgnoreCase);
        private static readonly Regex Feat = new Regex(@"\s+(feat\.?|ft\.?)\s.*$", RegexOptions.IgnoreCase);

        public static (string artist, string title) Clean(string artist, string title)
        {
            artist = (artist ?? "").Trim();
            title = (title ?? "").Trim();
            // YouTube: başlık genelde "Sanatçı - Şarkı (Official Video)", sanatçı alanı kanal adı olur.
            title = Remaster.Replace(title, "");
            var dash = title.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0 && (artist.Length == 0
                || artist.EndsWith("VEVO", StringComparison.OrdinalIgnoreCase)
                || artist.EndsWith(" - Topic", StringComparison.OrdinalIgnoreCase)
                || title.StartsWith(artist, StringComparison.OrdinalIgnoreCase)
                || Junk.IsMatch(title)))
            {
                artist = title.Substring(0, dash).Trim();
                title = title.Substring(dash + 3).Trim();
            }
            title = Junk.Replace(title, "");
            title = Remaster.Replace(title, "");
            title = Feat.Replace(title, "").Trim();
            artist = Regex.Replace(artist, @"\s*-\s*Topic$", "", RegexOptions.IgnoreCase);
            artist = Regex.Replace(artist, @"VEVO$", "", RegexOptions.IgnoreCase).Trim();
            var comma = artist.IndexOfAny(new[] { ',', '&' });
            if (comma > 0) artist = artist.Substring(0, comma).Trim();
            return (artist, title);
        }
    }
}
