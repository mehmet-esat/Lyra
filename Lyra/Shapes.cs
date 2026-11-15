using System;
using System.Collections.Generic;
using System.Windows;

namespace Lyra
{
    /// <summary>
    /// Uydurma takımyıldızlar: gerçekleri gibi pek bir şeye benzemeyen, düzensiz yıldız desenleri.
    /// Her biri sabit bir tohumdan üretilir (her seferinde aynı şekil): bir ana zincir, bazen dört köşeli bir
    /// "gövde", birkaç dal. Adları gerçek takımyıldız adları gibi uydurma (Türkçe · Latince).
    /// </summary>
    public static class Shapes
    {
        private static readonly (string name, int seed)[] Catalog =
        {
            ("Kuzgun Kanadı · Ala Corvi", 11),
            ("Gümüş Mızrak · Hasta Argentea", 23),
            ("Yolcu · Viator", 37),
            ("Fener · Lanterna", 41),
            ("Kayıkçı · Navicularius", 59),
            ("Sarmaşık · Hedera", 67),
            ("Kılıç Taşıyan · Ensifer", 73),
            ("Göl · Lacus", 89),
            ("Atlı · Eques", 97),
            ("Örümcek · Aranea", 103),
            ("Testi · Urna", 113),
            ("Geyik · Cervus", 127),
            ("Semender · Salamandra", 131),
            ("Kâhin · Augur", 149),
            ("Ateş Kuşu · Avis Ignea", 157),
            ("Değirmen · Mola", 167),
            ("Kuyu · Puteus", 179),
            ("Akbaba · Vultur", 191),
        };

        public static IEnumerable<Constellation> All()
        {
            foreach (var (name, seed) in Catalog) yield return Generate(name, seed);
        }

        public static Constellation Generate(string name, int seed)
        {
            var rnd = new Random(seed);
            var pts = new List<Point>();
            var edges = new List<(int a, int b)>();
            const double MinGap = 0.6;

            bool Free(Point p)
            {
                foreach (var q in pts) if ((q - p).Length < MinGap) return false;
                return true;
            }
            bool Crosses(Point a, Point b, int skip)
            {
                foreach (var (i, j) in edges)
                {
                    if (i == skip || j == skip) continue;
                    if (Intersect(a, b, pts[i], pts[j])) return true;
                }
                return false;
            }
            // from yıldızından açı/adımla yeni yıldız dener; olursa indeksini döner
            int Try(int from, double ang, double step)
            {
                var p = pts[from] + new Vector(Math.Cos(ang), Math.Sin(ang)) * step;
                if (!Free(p) || Crosses(pts[from], p, from)) return -1;
                pts.Add(p);
                edges.Add((from, pts.Count - 1));
                return pts.Count - 1;
            }

            int target = 14 + rnd.Next(6); // 14-19 yıldız

            // 1) Ana zincir: yavaşça kıvrılan, adımları düzensiz bir yol
            pts.Add(new Point(0, 0));
            var chain = new List<int> { 0 };
            // ekran geniş: ana zincir çoğunlukla yana doğru uzansın
            double dir = (rnd.NextDouble() - 0.5) * 1.1 + (rnd.Next(2) == 0 ? 0 : Math.PI);
            int chainLen = 6 + rnd.Next(3);
            for (int i = 1; i < chainLen; i++)
            {
                for (int tries = 0; tries < 10; tries++)
                {
                    var ang = dir + (rnd.NextDouble() - 0.5) * 1.5;
                    // çok dikleşmesin
                    var vy = Math.Sin(ang); if (Math.Abs(vy) > 0.85) continue;
                    var idx = Try(chain[^1], ang, 0.7 + rnd.NextDouble() * 1.0);
                    if (idx >= 0) { chain.Add(idx); dir = ang; break; }
                }
            }

            // 2) Bazen zincirin ortasında dört köşeli bir gövde (Pegasus'un karesi, Orion'un gövdesi gibi)
            if (rnd.NextDouble() < 0.55 && chain.Count > 3)
            {
                int k = chain[1 + rnd.Next(chain.Count - 2)];
                var a1 = rnd.NextDouble() * Math.PI * 2;
                var a2 = a1 + (Math.PI / 2) * (0.7 + rnd.NextDouble() * 0.5) * (rnd.Next(2) == 0 ? 1 : -1);
                var v1 = new Vector(Math.Cos(a1), Math.Sin(a1)) * (0.8 + rnd.NextDouble() * 0.6);
                var v2 = new Vector(Math.Cos(a2), Math.Sin(a2)) * (0.8 + rnd.NextDouble() * 0.6);
                var skew = new Vector(rnd.NextDouble() - 0.5, rnd.NextDouble() - 0.5) * 0.4;
                var p1 = pts[k] + v1; var p2 = pts[k] + v1 + v2 + skew; var p3 = pts[k] + v2;
                if (Free(p1) && Free(p2) && Free(p3) && (p1 - p3).Length > MinGap
                    && !Crosses(pts[k], p1, k) && !Crosses(p1, p2, -1) && !Crosses(p2, p3, -1) && !Crosses(p3, pts[k], k))
                {
                    pts.Add(p1); int i1 = pts.Count - 1;
                    pts.Add(p2); int i2 = pts.Count - 1;
                    pts.Add(p3); int i3 = pts.Count - 1;
                    edges.Add((k, i1)); edges.Add((i1, i2)); edges.Add((i2, i3)); edges.Add((i3, k));
                }
            }

            // 3) Dallar: hedef sayıya ulaşana kadar, az bağlantılı yıldızlardan kısa kollar
            int guard = 0;
            while (pts.Count < target && guard++ < 200)
            {
                int from = rnd.Next(pts.Count);
                int deg = 0;
                foreach (var (a, b) in edges) if (a == from || b == from) deg++;
                if (deg > 2) continue;
                double bd = rnd.NextDouble() * Math.PI * 2;
                int len = 2 + rnd.Next(3), cur = from;
                for (int s = 0; s < len && pts.Count < target; s++)
                {
                    int got = -1;
                    for (int tries = 0; tries < 6 && got < 0; tries++)
                    {
                        var ang = bd + (rnd.NextDouble() - 0.5) * 1.2;
                        got = Try(cur, ang, 0.65 + rnd.NextDouble() * 0.8);
                        if (got >= 0) bd = ang;
                    }
                    if (got < 0) break;
                    cur = got;
                }
            }

            // Parlaklıklar: çoğu sönük, bir iki parlak yıldız
            var shape = new Constellation.Shape(name);
            var bright = new HashSet<int> { rnd.Next(pts.Count), rnd.Next(pts.Count) };
            for (int i = 0; i < pts.Count; i++)
            {
                var mag = bright.Contains(i) ? 0.3 + rnd.NextDouble() * 1.2 : 2.2 + rnd.NextDouble() * 2.4;
                shape.P(pts[i].X, pts[i].Y, mag);
            }
            foreach (var (a, b) in edges) shape.E(a, b);
            return shape.Done();
        }

        private static bool Intersect(Point p1, Point p2, Point p3, Point p4)
        {
            double D(Point a, Point b, Point c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            double d1 = D(p3, p4, p1), d2 = D(p3, p4, p2), d3 = D(p1, p2, p3), d4 = D(p1, p2, p4);
            return ((d1 > 0) != (d2 > 0)) && ((d3 > 0) != (d4 > 0));
        }
    }
}
