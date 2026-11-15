using System;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Lyra
{
    /// <summary>Hoparlörden çıkan sesi dinleyip (loopback) ritim seviyesini hesaplar.</summary>
    public class AudioLevelService : IDisposable
    {
        private WasapiLoopbackCapture _cap;
        private readonly object _lock = new object();
        private float _peak, _bass, _lp;
        private float _gain = 4f;
        private float _bassAvg = 0.05f;

        /// <summary>0..1 arası anlık seviye (genel).</summary>
        public float Level { get; private set; }
        /// <summary>0..1 arası bas vuruşu.</summary>
        public float Beat { get; private set; }

        public bool Running => _cap != null;

        public void Start()
        {
            if (_cap != null) return;
            try
            {
                _cap = new WasapiLoopbackCapture();
                _cap.DataAvailable += OnData;
                _cap.RecordingStopped += (s, e) => { };
                _cap.StartRecording();
            }
            catch
            {
                _cap = null;
            }
        }

        public void Stop()
        {
            try { _cap?.StopRecording(); } catch { }
            try { _cap?.Dispose(); } catch { }
            _cap = null;
            Level = 0; Beat = 0;
        }

        private void OnData(object sender, WaveInEventArgs e)
        {
            var fmt = _cap?.WaveFormat;
            if (fmt == null || e.BytesRecorded == 0) return;
            int ch = fmt.Channels;
            float peak = 0, bassSum = 0;
            int frames = 0;
            // ~120 Hz alçak geçiren filtre katsayısı
            float a = 1f - (float)Math.Exp(-2 * Math.PI * 120 / fmt.SampleRate);
            if (fmt.Encoding == WaveFormatEncoding.IeeeFloat || (fmt is WaveFormatExtensible && fmt.BitsPerSample == 32))
            {
                int step = 4 * ch;
                for (int i = 0; i + step <= e.BytesRecorded; i += step)
                {
                    float s = 0;
                    for (int c = 0; c < ch; c++) s += BitConverter.ToSingle(e.Buffer, i + c * 4);
                    s /= ch;
                    var abs = Math.Abs(s);
                    if (abs > peak) peak = abs;
                    _lp += a * (s - _lp);
                    bassSum += _lp * _lp;
                    frames++;
                }
            }
            else if (fmt.BitsPerSample == 16)
            {
                int step = 2 * ch;
                for (int i = 0; i + step <= e.BytesRecorded; i += step)
                {
                    float s = 0;
                    for (int c = 0; c < ch; c++) s += BitConverter.ToInt16(e.Buffer, i + c * 2) / 32768f;
                    s /= ch;
                    var abs = Math.Abs(s);
                    if (abs > peak) peak = abs;
                    _lp += a * (s - _lp);
                    bassSum += _lp * _lp;
                    frames++;
                }
            }
            if (frames == 0) return;
            float bassRms = (float)Math.Sqrt(bassSum / frames);
            lock (_lock)
            {
                _peak = peak;
                _bass = bassRms;
            }
        }

        /// <summary>UI zamanlayıcısından her karede çağrılır; değerleri yumuşatır.</summary>
        public void Tick()
        {
            float peak, bass;
            lock (_lock) { peak = _peak; bass = _bass; _peak *= 0.6f; _bass *= 0.6f; }

            // Otomatik kazanç: sessiz şarkılar da ışığı yaksın
            if (peak > 0.001f)
            {
                var target = 0.9f / Math.Max(peak, 0.05f);
                _gain += (Math.Min(target, 12f) - _gain) * 0.01f;
            }
            var lvl = Math.Min(1f, peak * _gain * 0.8f);
            Level = lvl > Level ? Level + (lvl - Level) * 0.6f : Level * 0.88f;

            _bassAvg += (bass - _bassAvg) * 0.02f;
            var b = _bassAvg > 0.0005f ? (bass / _bassAvg - 1f) * 0.9f : 0f;
            b = Math.Clamp(b, 0f, 1f);
            Beat = b > Beat ? b : Beat * 0.85f;
        }

        public void Dispose() => Stop();
    }
}
