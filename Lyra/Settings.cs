using System;
using System.IO;
using System.Text.Json;

namespace Lyra
{
    public class AppSettings
    {
        public bool IslandEnabled { get; set; } = true;
        public string IslandShape { get; set; } = "Floating"; // Floating | Classic
        public double IslandScale { get; set; } = 1.0;
        public bool HideInFullscreen { get; set; } = true;
        public bool AllMonitors { get; set; } = true;

        public bool BeatGlowEnabled { get; set; } = true;
        public double BeatGlowIntensity { get; set; } = 1.0;

        public bool DesktopEnabled { get; set; } = false;
        public string DesktopStyle { get; set; } = "Turntable"; // Turntable | Aura
        public bool DesktopShowLyrics { get; set; } = true;
        public double DesktopLeft { get; set; } = double.NaN;
        public double DesktopTop { get; set; } = double.NaN;

        public string LyricsStyle { get; set; } = "Lines"; // Lines | BigWords | Stars (takımyıldız) | StarsRandom
        public string LyricsBackground { get; set; } = "Aura"; // Black | Cover | Aura

        public string City { get; set; } = "İstanbul";
        public bool WeatherEnabled { get; set; } = true;

        public bool StartWithWindows { get; set; } = false;
        /// <summary>Tepsi simgesi bir kez görev çubuğuna çıkarıldı mı (sonra kullanıcı gizlerse dokunulmaz).</summary>
        public bool TrayPromoted { get; set; } = false;

        private static readonly JsonSerializerOptions Opts = new JsonSerializerOptions
        {
            WriteIndented = true,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals
        };

        private static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Lyra");
        private static string FilePath => Path.Combine(Dir, "settings.json");

        public static AppSettings Load()
        {
            try
            {
                // Eski adla (Plak) kaydedilmiş ayarları bir kereliğine yeni yere taşı
                var old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Plak", "settings.json");
                if (!File.Exists(FilePath) && File.Exists(old))
                {
                    Directory.CreateDirectory(Dir);
                    File.Copy(old, FilePath);
                }
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Opts) ?? new AppSettings();
            }
            catch { }
            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Opts));
            }
            catch { }
        }

        public static void ApplyStartup(bool enable)
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
                if (key == null) return;
                key.DeleteValue("Plak", false); // eski adla kalmış kayıt
                if (enable) key.SetValue("Lyra", "\"" + Environment.ProcessPath + "\"");
                else key.DeleteValue("Lyra", false);
            }
            catch { }
        }
    }
}
