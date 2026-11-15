using System;
using System.Collections.Generic;
using NAudio.CoreAudioApi;

namespace Lyra
{
    /// <summary>
    /// Şarkıyı çalan uygulamanın kendi ses seviyesi (Windows ses karıştırıcısındaki o uygulamanın çubuğu).
    /// Uygulamanın ses oturumu bulunamazsa Windows ana sesine döner.
    /// </summary>
    public static class VolumeService
    {
        private static MMDeviceEnumerator _enum;
        private static readonly Dictionary<uint, string> _procNames = new Dictionary<uint, string>();

        private static MMDevice Device()
        {
            try
            {
                _enum ??= new MMDeviceEnumerator();
                return _enum.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            }
            catch { return null; }
        }

        private static AudioEndpointVolume Endpoint() => Device()?.AudioEndpointVolume;

        private static string ProcName(uint pid)
        {
            if (_procNames.TryGetValue(pid, out var n)) return n;
            try { n = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant(); }
            catch { n = ""; }
            if (_procNames.Count > 200) _procNames.Clear();
            _procNames[pid] = n;
            return n;
        }

        /// <summary>Çalan uygulamaya ait ses oturumları (Chrome gibi birden çok olabilir).</summary>
        private static List<SimpleAudioVolume> AppSessions()
        {
            var list = new List<SimpleAudioVolume>();
            var app = (App.Media?.Track?.AppId ?? "").ToLowerInvariant();
            if (app.Length == 0) return list;
            // "Spotify.exe", "chrome", "SpotifyAB.SpotifyMusic_xxx!Spotify" → karşılaştırma için sade ad
            var bare = app.EndsWith(".exe") ? app.Substring(0, app.Length - 4) : app;
            try
            {
                var dev = Device();
                if (dev == null) return list;
                var mgr = dev.AudioSessionManager;
                mgr.RefreshSessions();
                var sessions = mgr.Sessions;
                for (int i = 0; i < sessions.Count; i++)
                {
                    var s = sessions[i];
                    if (s.IsSystemSoundsSession) continue;
                    var name = ProcName(s.GetProcessID);
                    if (name.Length < 3) continue;
                    if (name == bare || app.Contains(name) || bare.Contains(name))
                        list.Add(s.SimpleAudioVolume);
                }
            }
            catch { }
            return list;
        }

        /// <summary>0..1</summary>
        public static double Get()
        {
            try
            {
                var s = AppSessions();
                if (s.Count > 0) return s[0].Volume;
                return Endpoint()?.MasterVolumeLevelScalar ?? 0;
            }
            catch { return 0; }
        }

        public static void Set(double v)
        {
            v = Math.Clamp(v, 0, 1);
            try
            {
                var s = AppSessions();
                if (s.Count > 0)
                {
                    foreach (var x in s) { x.Volume = (float)v; if (v > 0 && x.Mute) x.Mute = false; }
                    return;
                }
                var ep = Endpoint();
                if (ep == null) return;
                ep.MasterVolumeLevelScalar = (float)v;
                if (v > 0 && ep.Mute) ep.Mute = false;
            }
            catch { }
        }

        public static bool IsMuted()
        {
            try
            {
                var s = AppSessions();
                if (s.Count > 0) return s[0].Mute;
                return Endpoint()?.Mute ?? false;
            }
            catch { return false; }
        }

        public static void ToggleMute()
        {
            try
            {
                var s = AppSessions();
                if (s.Count > 0) { var m = !s[0].Mute; foreach (var x in s) x.Mute = m; return; }
                var ep = Endpoint();
                if (ep != null) ep.Mute = !ep.Mute;
            }
            catch { }
        }
    }
}
