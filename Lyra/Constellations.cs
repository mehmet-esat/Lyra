using System;
using System.Collections.Generic;
using System.Windows;

namespace Lyra
{
    /// <summary>
    /// Gerçek takımyıldızlar: yıldızların gökyüzü koordinatları (sağ açıklık saat, dik açıklık derece, parlaklık kadir)
    /// ve geleneksel çizgileri. Konumlar yaklaşık (J2000); amaç atlas değil, tanınan şekiller.
    /// </summary>
    public class Constellation
    {
        public string Name;
        public (double ra, double dec, double mag)[] Stars;
        public (int a, int b)[] Edges;
        /// <summary>Uydurma desenler: koordinatlar gökyüzü değil düz (x sağa, y yukarı).</summary>
        public bool Planar;

        private Constellation(string name, (double, double, double)[] stars, (int, int)[] edges, bool planar)
        {
            Name = name; Stars = stars; Edges = edges; Planar = planar;
        }

        private Constellation(string name, (double, double, double)[] stars, string edges)
        {
            Name = name;
            Stars = stars;
            var list = new List<(int, int)>();
            foreach (var chain in edges.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                // "0-1-2" zinciri → 0-1, 1-2
                var p = chain.Split('-');
                for (int i = 0; i + 1 < p.Length; i++) list.Add((int.Parse(p[i]), int.Parse(p[i + 1])));
            }
            Edges = list.ToArray();
        }

        /// <summary>
        /// Yıldızları düzleme yansıtır (gökyüzüne bakar gibi: kuzey yukarı, doğu solda). Sonuç 0..1 kutusunda değil,
        /// kendi biriminde; çağıran ölçekler.
        /// </summary>
        public Point[] Project()
        {
            if (Planar)
            {
                var flat = new Point[Stars.Length];
                for (int i = 0; i < Stars.Length; i++) flat[i] = new Point(Stars[i].ra, -Stars[i].dec);
                return flat;
            }
            var v = new (double x, double y, double z)[Stars.Length];
            double cx = 0, cy = 0, cz = 0;
            for (int i = 0; i < Stars.Length; i++)
            {
                double a = Stars[i].ra * 15 * Math.PI / 180, d = Stars[i].dec * Math.PI / 180;
                v[i] = (Math.Cos(d) * Math.Cos(a), Math.Cos(d) * Math.Sin(a), Math.Sin(d));
                cx += v[i].x; cy += v[i].y; cz += v[i].z;
            }
            var cl = Math.Sqrt(cx * cx + cy * cy + cz * cz);
            cx /= cl; cy /= cl; cz /= cl;
            // doğu = kuzey kutbu × merkez, kuzey = merkez × doğu
            double ex = -cy, ey = cx, ez = 0;
            var el = Math.Sqrt(ex * ex + ey * ey);
            if (el < 1e-9) { ex = 1; ey = 0; el = 1; }
            ex /= el; ey /= el;
            double nx = cy * ez - cz * ey, ny = cz * ex - cx * ez, nz = cx * ey - cy * ex;
            var pts = new Point[Stars.Length];
            for (int i = 0; i < Stars.Length; i++)
            {
                var dot = v[i].x * cx + v[i].y * cy + v[i].z * cz;   // gnomonik yansıtma
                var east = (v[i].x * ex + v[i].y * ey + v[i].z * ez) / dot;
                var north = (v[i].x * nx + v[i].y * ny + v[i].z * nz) / dot;
                pts[i] = new Point(-east, -north);
            }
            return pts;
        }

        /// <summary>Kelimelerin yıldızlara konacağı sıra: çizgileri takip ederek (ilk yıldızdan derinlemesine).</summary>
        public int[] FillOrder()
        {
            var adj = Neighbors();
            var seen = new bool[Stars.Length];
            var order = new List<int>();
            void Visit(int i)
            {
                seen[i] = true; order.Add(i);
                foreach (var j in adj[i]) if (!seen[j]) Visit(j);
            }
            for (int i = 0; i < Stars.Length; i++) if (!seen[i]) Visit(i);
            return order.ToArray();
        }

        public List<int>[] Neighbors()
        {
            var adj = new List<int>[Stars.Length];
            for (int i = 0; i < adj.Length; i++) adj[i] = new List<int>();
            foreach (var (a, b) in Edges) { adj[a].Add(b); adj[b].Add(a); }
            return adj;
        }

        private static Constellation[] _all;
        /// <summary>Gerçek takımyıldızlar + uydurma desenler (ilk kullanımda kurulur).</summary>
        public static Constellation[] All => _all ??= Build();

        private static Constellation[] Build()
        {
            var list = new List<Constellation>(Real);
            list.AddRange(Shapes.All());
            return list.ToArray();
        }

        private static readonly Constellation[] Real =
        {
            new Constellation("Yaz Üçgeni · Kuğu, Çalgı, Kartal", new[]
            {
                (20.690, 45.28, 1.3),  // 0 Deneb
                (20.370, 40.26, 2.2),  // 1 Sadr
                (19.938, 35.08, 3.9),  // 2 η Cyg
                (19.512, 27.96, 3.1),  // 3 Albireo
                (19.750, 45.13, 2.9),  // 4 δ Cyg
                (20.770, 33.97, 2.5),  // 5 Gienah
                (21.216, 30.23, 3.2),  // 6 ζ Cyg
                (19.495, 51.73, 3.8),  // 7 ι Cyg
                (19.285, 53.37, 3.8),  // 8 κ Cyg
                (18.616, 38.78, 0.0),  // 9 Vega
                (18.739, 39.67, 4.7),  // 10 ε Lyr
                (18.746, 37.61, 4.4),  // 11 ζ Lyr
                (18.908, 36.90, 4.3),  // 12 δ Lyr
                (18.982, 32.69, 3.2),  // 13 Sulafat
                (18.835, 33.36, 3.5),  // 14 Sheliak
                (19.846, 8.87, 0.8),   // 15 Altair
                (19.771, 10.61, 2.7),  // 16 Tarazed
                (19.922, 6.41, 3.7),   // 17 Alshain
                (20.188, -0.82, 3.2),  // 18 θ Aql
                (19.425, 3.11, 3.4),   // 19 δ Aql
                (19.104, -4.88, 3.4),  // 20 λ Aql
                (19.090, 13.86, 3.0),  // 21 ζ Aql
            }, "0-1-2-3 1-4-7-8 1-5-6 10-9-11-12-13-14-11 16-15-17-18 15-19-20 19-21"),

            new Constellation("Kanatlı At ve Andromeda · Pegasus, Andromeda", new[]
            {
                (21.736, 9.88, 2.4),   // 0 Enif
                (22.170, 6.20, 3.5),   // 1 θ Peg
                (22.691, 10.83, 3.4),  // 2 ζ Peg
                (23.079, 15.21, 2.5),  // 3 Markab
                (0.221, 15.18, 2.8),   // 4 Algenib
                (0.140, 29.09, 2.1),   // 5 Alpheratz
                (23.063, 28.08, 2.4),  // 6 Scheat
                (22.833, 24.60, 3.5),  // 7 μ Peg
                (22.776, 23.57, 3.9),  // 8 λ Peg
                (22.117, 25.35, 3.8),  // 9 ι Peg
                (21.744, 25.65, 4.1),  // 10 κ Peg
                (22.717, 30.22, 2.9),  // 11 Matar
                (0.656, 30.86, 3.3),   // 12 δ And
                (1.162, 35.62, 2.1),   // 13 Mirach
                (2.065, 42.33, 2.1),   // 14 Almach
                (0.946, 38.50, 3.9),   // 15 μ And
                (0.830, 41.08, 4.5),   // 16 ν And
            }, "0-1-2-3-4-5-6-3 6-7-8-9-10 6-11 5-12-13-14 13-15-16"),

            new Constellation("Kraliçe ve Kahraman · Cassiopeia, Perseus", new[]
            {
                (0.153, 59.15, 2.3),   // 0 Caph
                (0.675, 56.54, 2.2),   // 1 Schedar
                (0.945, 60.72, 2.5),   // 2 Navi
                (1.430, 60.24, 2.7),   // 3 Ruchbah
                (1.907, 63.67, 3.4),   // 4 Segin
                (2.845, 55.90, 3.8),   // 5 η Per
                (3.080, 53.51, 2.9),   // 6 γ Per
                (3.405, 49.86, 1.8),   // 7 Mirfak
                (3.715, 47.79, 3.0),   // 8 δ Per
                (3.964, 40.01, 2.9),   // 9 ε Per
                (3.902, 31.88, 2.9),   // 10 ζ Per
                (3.158, 44.86, 3.8),   // 11 κ Per
                (3.136, 40.96, 2.1),   // 12 Algol
                (3.086, 38.84, 3.4),   // 13 ρ Per
            }, "0-1-2-3-4 5-6-7-8-9-10 7-11-12-13"),

            new Constellation("Çoban ve Kuzey Tacı · Boötes, Corona Borealis", new[]
            {
                (14.261, 19.18, -0.05),// 0 Arcturus
                (14.750, 27.07, 2.4),  // 1 Izar
                (15.258, 33.31, 3.5),  // 2 δ Boo
                (15.032, 40.39, 3.5),  // 3 Nekkar
                (14.535, 38.31, 3.0),  // 4 Seginus
                (14.530, 30.37, 3.6),  // 5 ρ Boo
                (13.911, 18.40, 2.7),  // 6 η Boo
                (14.686, 13.73, 3.8),  // 7 ζ Boo
                (15.549, 31.36, 4.1),  // 8 θ CrB
                (15.464, 29.11, 3.7),  // 9 β CrB
                (15.578, 26.71, 2.2),  // 10 Alphecca
                (15.712, 26.30, 3.8),  // 11 γ CrB
                (15.826, 26.07, 4.6),  // 12 δ CrB
                (15.960, 26.88, 4.2),  // 13 ε CrB
                (16.024, 29.85, 4.9),  // 14 ι CrB
            }, "0-1-2-3-4-5-0 0-6 0-7 8-9-10-11-12-13-14"),

            new Constellation("Büyükayı · Ursa Major", new[]
            {
                (13.792, 49.31, 1.9),  // 0 Alkaid
                (13.399, 54.93, 2.2),  // 1 Mizar
                (12.900, 55.96, 1.8),  // 2 Alioth
                (12.257, 57.03, 3.3),  // 3 Megrez
                (11.062, 61.75, 1.8),  // 4 Dubhe
                (11.031, 56.38, 2.4),  // 5 Merak
                (11.897, 53.69, 2.4),  // 6 Phecda
                (8.504, 60.72, 3.4),   // 7 Muscida
                (9.548, 51.68, 3.2),   // 8 θ UMa
                (8.987, 48.04, 3.1),   // 9 Talitha
            }, "0-1-2-3-4-5-6-3 4-7 5-8-9"),

            new Constellation("Avcı · Orion", new[]
            {
                (5.585, 9.93, 3.4),    // 0 Meissa
                (5.919, 7.41, 0.5),    // 1 Betelgeuse
                (5.679, -1.94, 1.8),   // 2 Alnitak
                (5.604, -1.20, 1.7),   // 3 Alnilam
                (5.533, -0.30, 2.2),   // 4 Mintaka
                (5.419, 6.35, 1.6),    // 5 Bellatrix
                (5.796, -9.67, 2.1),   // 6 Saiph
                (5.242, -8.20, 0.1),   // 7 Rigel
                (4.830, 6.96, 3.2),    // 8 π3
                (4.843, 8.90, 4.4),    // 9 π2
                (4.853, 5.61, 3.7),    // 10 π4
                (4.904, 2.44, 3.7),    // 11 π5
                (6.065, 9.65, 4.1),    // 12 μ Ori
                (6.200, 14.21, 4.5),   // 13 ξ Ori
            }, "0-1-2-3-4-5-0 2-6 4-7 5-8-9 8-10-11 1-12-13"),

            new Constellation("Akrep · Scorpius", new[]
            {
                (16.091, -19.81, 2.6), // 0 Acrab
                (16.006, -22.62, 2.3), // 1 Dschubba
                (15.981, -26.11, 2.9), // 2 π
                (16.353, -25.59, 2.9), // 3 σ
                (16.490, -26.43, 1.0), // 4 Antares
                (16.598, -28.22, 2.8), // 5 τ
                (16.836, -34.29, 2.3), // 6 ε
                (16.864, -38.05, 3.0), // 7 μ
                (16.910, -42.36, 3.6), // 8 ζ
                (17.203, -43.24, 3.3), // 9 η
                (17.622, -43.00, 1.9), // 10 Sargas
                (17.793, -40.13, 3.0), // 11 ι
                (17.708, -39.03, 2.4), // 12 κ
                (17.560, -37.10, 1.6), // 13 Shaula
                (17.513, -37.30, 2.7), // 14 Lesath
            }, "0-1-2 1-3-4-5-6-7-8-9-10-11-12-13-14"),

            new Constellation("Aslan · Leo", new[]
            {
                (9.764, 23.77, 3.0),   // 0 ε
                (9.879, 26.01, 3.9),   // 1 Rasalas
                (10.278, 23.42, 3.4),  // 2 Adhafera
                (10.333, 19.84, 2.0),  // 3 Algieba
                (10.122, 16.76, 3.5),  // 4 η
                (10.139, 11.97, 1.4),  // 5 Regulus
                (11.237, 15.43, 3.3),  // 6 Chertan
                (11.818, 14.57, 2.1),  // 7 Denebola
                (11.235, 20.52, 2.6),  // 8 Zosma
            }, "0-1-2-3-4-5-6-7-8-3"),

            new Constellation("İkizler · Gemini", new[]
            {
                (7.577, 31.89, 1.6),   // 0 Castor
                (7.186, 30.25, 4.4),   // 1 τ
                (6.732, 25.13, 3.0),   // 2 Mebsuta
                (6.383, 22.51, 2.9),   // 3 Tejat
                (6.248, 22.51, 3.3),   // 4 Propus
                (7.755, 28.03, 1.1),   // 5 Pollux
                (7.598, 26.90, 4.1),   // 6 υ
                (7.335, 21.98, 3.5),   // 7 Wasat
                (7.068, 20.57, 3.9),   // 8 Mekbuda
                (6.629, 16.40, 1.9),   // 9 Alhena
                (7.741, 24.40, 3.6),   // 10 κ
            }, "4-3-2-1-0-5-6-7-8-9 5-10"),

            new Constellation("Boğa · Taurus", new[]
            {
                (5.438, 28.61, 1.7),   // 0 Elnath
                (4.477, 19.18, 3.5),   // 1 ε
                (4.382, 17.54, 3.8),   // 2 δ
                (4.330, 15.63, 3.6),   // 3 γ
                (4.478, 15.87, 3.4),   // 4 θ
                (4.599, 16.51, 0.9),   // 5 Aldebaran
                (5.627, 21.14, 3.0),   // 6 ζ
                (4.011, 12.49, 3.4),   // 7 λ
                (3.791, 24.11, 2.9),   // 8 Ülker (Pleiades)
            }, "0-1-2-3-4-5-6 3-7"),

        };

        /// <summary>Düz koordinatlı desen oluşturucu.</summary>
        public class Shape
        {
            private readonly List<(double, double, double)> _p = new List<(double, double, double)>();
            private readonly List<(int, int)> _e = new List<(int, int)>();
            private readonly string _name;
            private int _seed;
            public Shape(string name) { _name = name; _seed = name.Length * 7 + 3; }

            private double Hash() { _seed++; var v = Math.Sin(_seed * 12.9898 + 78.233) * 43758.5453; return v - Math.Floor(v); }

            /// <summary>Nokta ekler; parlaklık verilmezse 2-4 kadir arası (sabit, her seferinde aynı).</summary>
            public int P(double x, double y, double mag = double.NaN)
            {
                // hafif düzensizlik: çizilmiş değil gökyüzü gibi görünsün
                x += (Hash() - 0.5) * 0.06; y += (Hash() - 0.5) * 0.06;
                _p.Add((x, y, double.IsNaN(mag) ? 2.0 + Hash() * 2.2 : mag));
                return _p.Count - 1;
            }
            public void E(int a, int b) => _e.Add((a, b));
            public void Chain(params int[] i) { for (int k = 0; k + 1 < i.Length; k++) E(i[k], i[k + 1]); }

            /// <summary>Eğri boyunca n nokta; kapalıysa halka olur.</summary>
            public int[] Curve(Func<double, (double x, double y)> f, double t0, double t1, int n, bool closed)
            {
                var idx = new int[n];
                for (int i = 0; i < n; i++)
                {
                    var t = closed ? t0 + (t1 - t0) * i / n : t0 + (t1 - t0) * i / (n - 1);
                    var (x, y) = f(t);
                    idx[i] = P(x, y);
                }
                Chain(idx);
                if (closed) E(idx[n - 1], idx[0]);
                return idx;
            }

            public Constellation Done() => new Constellation(_name, _p.ToArray(), _e.ToArray(), true);
        }
    }
}
