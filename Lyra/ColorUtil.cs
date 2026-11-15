using System;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lyra
{
    public static class ColorUtil
    {
        /// <summary>
        /// Kapaktan 2-5 renklik bir palet çıkarır. Renk tonlarını gruplar, kapakta gerçekten
        /// çok yer kaplayan renkleri seçer ve onları zorla doyurmak yerine sadece ışık için
        /// biraz aydınlatır. Kapak siyah-beyazsa yumuşak beyaz/gri tonlar döner.
        /// </summary>
        public static List<Color> ExtractPalette(BitmapSource src)
        {
            var result = new List<Color>();
            try
            {
                var scaled = new TransformedBitmap(src, new ScaleTransform(40.0 / src.PixelWidth, 40.0 / src.PixelHeight));
                var conv = new FormatConvertedBitmap(scaled, PixelFormats.Bgra32, null, 0);
                int w = conv.PixelWidth, h = conv.PixelHeight;
                var px = new byte[w * h * 4];
                conv.CopyPixels(px, w * 4, 0);

                const int HB = 36; // 10 derecelik ton kovaları
                var weight = new double[HB];
                var sum = new (double r, double g, double b)[HB];
                double greyW = 0, greyV = 0, total = 0;
                for (int i = 0; i < px.Length; i += 4)
                {
                    double b = px[i] / 255.0, g = px[i + 1] / 255.0, r = px[i + 2] / 255.0;
                    ToHsv(r, g, b, out var hh, out var ss, out var vv);
                    total++;
                    if (vv < 0.12) continue;                // neredeyse siyah: sayma
                    if (ss < 0.18) { greyW += vv; greyV += vv * vv; continue; }
                    // doygun ve parlak pikseller biraz daha ağır basar ama baskın olmaz
                    var wt = 0.35 + ss * 0.65 * (0.4 + vv * 0.6);
                    int k = (int)(hh / 10.0) % HB;
                    weight[k] += wt;
                    sum[k].r += r * wt; sum[k].g += g * wt; sum[k].b += b * wt;
                }

                // Komşu kovaları birleştirerek yumuşat, sonra tepe noktalarını bul
                var smooth = new double[HB];
                for (int k = 0; k < HB; k++)
                    smooth[k] = weight[k] + 0.5 * (weight[(k + HB - 1) % HB] + weight[(k + 1) % HB]);

                var picked = new List<(int k, double w)>();
                var used = new bool[HB];
                double colorTotal = 0; foreach (var x in weight) colorTotal += x;
                for (int n = 0; n < 5; n++)
                {
                    int best = -1;
                    for (int k = 0; k < HB; k++)
                        if (!used[k] && (best < 0 || smooth[k] > smooth[best])) best = k;
                    if (best < 0 || smooth[best] <= 0) break;
                    if (picked.Count > 0 && smooth[best] < picked[0].w * 0.12) break; // çok küçük renkleri alma
                    picked.Add((best, smooth[best]));
                    for (int d = -3; d <= 3; d++) used[(best + d + HB) % HB] = true; // 30° içindeki benzerleri atla
                }

                foreach (var (k, _) in picked)
                {
                    double ww = 0, r = 0, g = 0, b = 0;
                    for (int d = -1; d <= 1; d++)
                    {
                        int j = (k + d + HB) % HB;
                        ww += weight[j]; r += sum[j].r; g += sum[j].g; b += sum[j].b;
                    }
                    if (ww <= 0) continue;
                    result.Add(Soften((r / ww, g / ww, b / ww)));
                }

                // Kapak çoğunlukla gri/siyah-beyazsa gri tonu da palete kat
                bool mostlyGrey = greyW > colorTotal * 1.5;
                if (result.Count == 0 || mostlyGrey)
                {
                    var v = greyW > 0 ? Math.Clamp(greyV / greyW, 0.55, 0.95) : 0.8;
                    var grey = Color.FromRgb((byte)(v * 255), (byte)(v * 250), (byte)(v * 245));
                    if (result.Count == 0) { result.Add(grey); result.Add(Shade(grey, 0.75)); }
                    else result.Insert(1, grey);
                }
                if (result.Count == 1) result.Add(Shade(result[0], 0.7)); // tek renk: aynı rengin koyu tonu
            }
            catch { }
            if (result.Count == 0) { result.Add(Color.FromRgb(0xE8, 0x5D, 0x3F)); result.Add(Color.FromRgb(0xB0, 0x3A, 0x5A)); }
            return result;
        }

        /// <summary>Eski API: paletin ilk iki rengi.</summary>
        public static (Color, Color) ExtractAccents(BitmapSource src)
        {
            var p = ExtractPalette(src);
            return (p[0], p.Count > 1 ? p[1] : p[0]);
        }

        /// <summary>Rengi korur; sadece ışık olarak görünür olacak kadar aydınlatır, aşırı doygunluğu kırpar.</summary>
        private static Color Soften((double r, double g, double b) c)
        {
            ToHsv(c.r, c.g, c.b, out var h, out var s, out var v);
            s = Math.Min(0.9, s * 1.08);
            v = Math.Clamp(v * 1.15, 0.62, 1.0);
            FromHsv(h, s, v, out var r, out var g, out var b);
            return Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
        }

        private static Color Shade(Color c, double f) => Color.FromRgb((byte)(c.R * f), (byte)(c.G * f), (byte)(c.B * f));

        /// <summary>Paletten döngüsel ve yumuşak geçişli renk örnekler (t: 0..1).</summary>
        public static Color Sample(IList<Color> pal, double t)
        {
            if (pal == null || pal.Count == 0) return Colors.White;
            if (pal.Count == 1) return pal[0];
            t = t - Math.Floor(t);
            var x = t * pal.Count;
            int i = (int)x;
            var f = x - i;
            f = f * f * (3 - 2 * f); // yumuşak geçiş
            var a = pal[i % pal.Count];
            var b = pal[(i + 1) % pal.Count];
            return Color.FromRgb((byte)(a.R + (b.R - a.R) * f), (byte)(a.G + (b.G - a.G) * f), (byte)(a.B + (b.B - a.B) * f));
        }

        private static (double, double, double) Avg((double r, double g, double b) s, double w)
            => w <= 0 ? (0.9, 0.4, 0.3) : (s.r / w, s.g / w, s.b / w);

        private static Color Vivid((double r, double g, double b) c)
        {
            ToHsv(c.r, c.g, c.b, out var h, out var s, out var v);
            s = Math.Max(s, 0.45);
            v = Math.Max(v, 0.85);
            FromHsv(h, s, v, out var r, out var g, out var b);
            return Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
        }

        private static Color Shift(Color c, double deg)
        {
            ToHsv(c.R / 255.0, c.G / 255.0, c.B / 255.0, out var h, out var s, out var v);
            FromHsv((h + deg) % 360, s, v, out var r, out var g, out var b);
            return Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
        }

        public static void ToHsv(double r, double g, double b, out double h, out double s, out double v)
        {
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            v = max;
            double d = max - min;
            s = max <= 0 ? 0 : d / max;
            if (d <= 0) { h = 0; return; }
            if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * (((b - r) / d) + 2);
            else h = 60 * (((r - g) / d) + 4);
            if (h < 0) h += 360;
        }

        public static void FromHsv(double h, double s, double v, out double r, out double g, out double b)
        {
            double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c;
            (r, g, b) = h < 60 ? (c, x, 0d) : h < 120 ? (x, c, 0d) : h < 180 ? (0d, c, x) : h < 240 ? (0d, x, c) : h < 300 ? (x, 0d, c) : (c, 0d, x);
            r += m; g += m; b += m;
        }

        public static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
    }
}
