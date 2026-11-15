using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using WF = System.Windows.Forms;

namespace Lyra
{
    /// <summary>Görev çubuğu bildirim alanındaki plak simgesi ve menüsü.</summary>
    public class Tray : IDisposable
    {
        private readonly App _app;
        private readonly WF.NotifyIcon _icon;
        private readonly WF.ToolStripMenuItem _island, _glow, _desktop, _now;

        public Tray(App app)
        {
            _app = app;
            _icon = new WF.NotifyIcon
            {
                Icon = MakeIcon(),
                Text = "Lyra",
                Visible = true
            };
            var menu = new WF.ContextMenuStrip();
            _now = new WF.ToolStripMenuItem("Çalan bir şey yok") { Enabled = false };
            menu.Items.Add(_now);
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add("Önceki", null, (s, e) => App.Media.Previous());
            menu.Items.Add("Oynat / Duraklat", null, (s, e) => App.Media.PlayPause());
            menu.Items.Add("Sonraki", null, (s, e) => App.Media.Next());
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add("Şarkı sözleri (tam ekran)", null, (s, e) => _app.ShowLyrics());
            _island = new WF.ToolStripMenuItem("Ada", null, (s, e) => { App.Settings.IslandEnabled = !App.Settings.IslandEnabled; _app.SaveAndApply(); });
            _glow = new WF.ToolStripMenuItem("Ritim ışığı", null, (s, e) => { App.Settings.BeatGlowEnabled = !App.Settings.BeatGlowEnabled; _app.SaveAndApply(); });
            _desktop = new WF.ToolStripMenuItem("Masaüstü plağı", null, (s, e) => _app.ToggleDesktop());
            menu.Items.Add(_island);
            menu.Items.Add(_glow);
            menu.Items.Add(_desktop);
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add("Ayarlar…", null, (s, e) => _app.ShowSettings());
            menu.Items.Add("Çıkış", null, (s, e) => _app.Quit());
            menu.Opening += (s, e) =>
            {
                var t = App.Media?.Track;
                _now.Text = t != null && t.Title.Length > 0 ? Trim(t.Title + " — " + t.Artist, 60) : "Çalan bir şey yok";
            };
            _icon.ContextMenuStrip = menu;
            _icon.MouseClick += (s, e) => { if (e.Button == WF.MouseButtons.Left) _app.ShowSettings(); };
            Sync();
            // Windows 11 yeni tepsi simgelerini "^" menüsüne saklar; ilk seferde görev çubuğuna çıkar.
            if (!App.Settings.TrayPromoted)
            {
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                int tries = 0;
                t.Tick += (s, e) => { if (Promote() || ++tries >= 10) t.Stop(); };
                t.Start();
            }
        }

        /// <summary>Simgeyi görev çubuğunda her zaman gösterir (HKCU\Control Panel\NotifyIconSettings\*\IsPromoted).</summary>
        private static bool Promote()
        {
            try
            {
                var exe = Environment.ProcessPath ?? "";
                using var root = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings", true);
                if (root == null) return false;   // Windows 10'da bu ayar yok
                bool found = false;
                foreach (var name in root.GetSubKeyNames())
                {
                    using var k = root.OpenSubKey(name, true);
                    if (k?.GetValue("ExecutablePath") is string path && string.Equals(path, exe, StringComparison.OrdinalIgnoreCase))
                    {
                        k.SetValue("IsPromoted", 1, Microsoft.Win32.RegistryValueKind.DWord);
                        found = true;
                    }
                }
                if (found) { App.Settings.TrayPromoted = true; App.Settings.Save(); }
                return found;
            }
            catch { return false; }
        }

        private static string Trim(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "…";

        public void Sync()
        {
            _island.Checked = App.Settings.IslandEnabled;
            _glow.Checked = App.Settings.BeatGlowEnabled;
            _desktop.Checked = App.Settings.DesktopEnabled;
        }

        public void ShowBalloon(string title, string text)
        {
            try { _icon.ShowBalloonTip(5000, title, text, WF.ToolTipIcon.None); } catch { }
        }

        /// <summary>Uygulamanın simgesi (Lyra.ico); bulunamazsa kodla çizer.</summary>
        public static Icon MakeIcon()
        {
            try
            {
                var res = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Lyra.ico"));
                if (res != null) using (res.Stream) return new Icon(res.Stream, WF.SystemInformation.SmallIconSize);
            }
            catch { }
            return DrawIcon();
        }

        private static Icon DrawIcon()
        {
            using var bmp = new Bitmap(64, 64);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using var rec = new SolidBrush(Color.FromArgb(255, 18, 18, 20));
                g.FillEllipse(rec, 2, 2, 60, 60);
                using var groove = new Pen(Color.FromArgb(70, 255, 255, 255), 1.5f);
                g.DrawEllipse(groove, 9, 9, 46, 46);
                g.DrawEllipse(groove, 15, 15, 34, 34);
                using var label = new SolidBrush(Color.FromArgb(255, 232, 93, 63));
                g.FillEllipse(label, 21, 21, 22, 22);
                using var hole = new SolidBrush(Color.FromArgb(255, 18, 18, 20));
                g.FillEllipse(hole, 29, 29, 6, 6);
                using var rim = new Pen(Color.FromArgb(120, 255, 255, 255), 2f);
                g.DrawEllipse(rim, 2, 2, 60, 60);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }

        public void Dispose()
        {
            _icon.Visible = false;
            _icon.Dispose();
        }
    }
}
