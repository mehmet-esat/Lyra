using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace Lyra
{
    public class WeatherHour
    {
        public DateTime Time;
        public double Temp;
        public int Code;
        public int RainChance;
    }

    public class WeatherInfo
    {
        public string City;
        public double Temp;
        public int Code;
        public double High, Low;
        public List<WeatherHour> Hours = new List<WeatherHour>();
        public string RainAlert;
    }

    /// <summary>Hava durumu: Open-Meteo (ücretsiz, anahtarsız).</summary>
    public static class WeatherService
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        private static string _geoCity;
        private static double _lat, _lon;
        private static string _resolvedName;

        public static async Task<WeatherInfo> GetAsync(string city)
        {
            if (string.IsNullOrWhiteSpace(city)) return null;
            try
            {
                if (_geoCity != city)
                {
                    var g = await Http.GetStringAsync($"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(city)}&count=1&language=tr&format=json");
                    using var gd = JsonDocument.Parse(g);
                    if (!gd.RootElement.TryGetProperty("results", out var rs) || rs.GetArrayLength() == 0) return null;
                    var r0 = rs[0];
                    _lat = r0.GetProperty("latitude").GetDouble();
                    _lon = r0.GetProperty("longitude").GetDouble();
                    _resolvedName = r0.TryGetProperty("name", out var n) ? n.GetString() : city;
                    _geoCity = city;
                }
                var inv = CultureInfo.InvariantCulture;
                var url = "https://api.open-meteo.com/v1/forecast?latitude=" + _lat.ToString(inv) + "&longitude=" + _lon.ToString(inv) +
                          "&current=temperature_2m,weather_code&hourly=temperature_2m,weather_code,precipitation_probability" +
                          "&daily=temperature_2m_max,temperature_2m_min&forecast_days=2&timezone=auto";
                var j = await Http.GetStringAsync(url);
                using var d = JsonDocument.Parse(j);
                var root = d.RootElement;
                var w = new WeatherInfo { City = _resolvedName };
                var cur = root.GetProperty("current");
                w.Temp = cur.GetProperty("temperature_2m").GetDouble();
                w.Code = cur.GetProperty("weather_code").GetInt32();
                var daily = root.GetProperty("daily");
                w.High = daily.GetProperty("temperature_2m_max")[0].GetDouble();
                w.Low = daily.GetProperty("temperature_2m_min")[0].GetDouble();

                var hourly = root.GetProperty("hourly");
                var times = hourly.GetProperty("time");
                var temps = hourly.GetProperty("temperature_2m");
                var codes = hourly.GetProperty("weather_code");
                var rain = hourly.GetProperty("precipitation_probability");
                // Saatler konum saat diliminde; şu anki yerel saati oradan hesapla.
                var offset = root.TryGetProperty("utc_offset_seconds", out var off) ? off.GetInt32() : 0;
                var localNow = DateTime.UtcNow.AddSeconds(offset);
                for (int i = 0; i < times.GetArrayLength() && w.Hours.Count < 6; i++)
                {
                    var t = DateTime.Parse(times[i].GetString(), inv);
                    if (t.AddHours(1) <= localNow) continue;
                    w.Hours.Add(new WeatherHour
                    {
                        Time = t,
                        Temp = temps[i].GetDouble(),
                        Code = codes[i].GetInt32(),
                        RainChance = rain[i].ValueKind == JsonValueKind.Number ? rain[i].GetInt32() : 0
                    });
                }
                foreach (var h in w.Hours)
                {
                    if (h.Time <= localNow) continue;
                    if (IsRain(h.Code) || h.RainChance >= 60)
                    {
                        w.RainAlert = (IsSnow(h.Code) ? "Kar " : "Yağmur ") + h.Time.ToString("HH:mm");
                        break;
                    }
                }
                return w;
            }
            catch { return null; }
        }

        public static bool IsRain(int c) => (c >= 51 && c <= 67) || (c >= 80 && c <= 82) || c >= 95;
        public static bool IsSnow(int c) => (c >= 71 && c <= 77) || c == 85 || c == 86;

        public static string Icon(int c)
        {
            if (c == 0) return "☀";
            if (c <= 2) return "⛅";
            if (c == 3) return "☁";
            if (c == 45 || c == 48) return "≋";
            if (IsSnow(c)) return "❄";
            if (c >= 95) return "⚡";
            if (IsRain(c)) return "☂";
            return "☁";
        }

        public static string Describe(int c)
        {
            if (c == 0) return "Açık";
            if (c <= 2) return "Parçalı bulutlu";
            if (c == 3) return "Kapalı";
            if (c == 45 || c == 48) return "Sisli";
            if (c >= 51 && c <= 57) return "Çisenti";
            if (c >= 61 && c <= 67) return "Yağmurlu";
            if (IsSnow(c)) return "Karlı";
            if (c >= 80 && c <= 82) return "Sağanak";
            if (c >= 95) return "Fırtına";
            return "";
        }
    }
}
