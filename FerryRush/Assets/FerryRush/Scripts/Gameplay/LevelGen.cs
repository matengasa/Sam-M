using System.Collections.Generic;
using UnityEngine;

namespace FerryRush
{
    public struct VehicleSpec
    {
        public Vector2Int rear;   // the rearmost cell
        public Vector2Int dir;    // facing: (0,1) north, (1,0) east, (0,-1) south, (-1,0) west
        public int length;        // 1 car, 2 van, 3 car with boat trailer
        public int color;         // index into Palette.Match
    }

    // Seeded lot layouts that are always solvable on the lot: each vehicle is placed so its
    // path to the lot edge is clear of everything placed before it, so removing them newest
    // first always works and at least one vehicle can always leave.
    public static class LevelGen
    {
        public static readonly Vector2Int[] Dirs =
            { new(0, 1), new(1, 0), new(0, -1), new(-1, 0) };

        public static int ColorsFor(int level) => level <= 2 ? 2 : level <= 4 ? 3 : 4;

        // Each colour totals 8 deck spaces: exactly one full ferry, if the player packs well.
        public static int UnitsPerColor(int level) => 8;

        public static List<VehicleSpec> Generate(int level, int width, int height)
        {
            int colors = ColorsFor(level);
            for (int attempt = 0; attempt < 400; attempt++)
            {
                var rng = new System.Random(level * 7919 + attempt * 104729 + 17);
                var sizes = new List<(int len, int color)>();
                for (int c = 0; c < colors; c++)
                {
                    int left = UnitsPerColor(level);
                    while (left > 0)
                    {
                        int len = PickLength(rng, level, left);
                        sizes.Add((len, c));
                        left -= len;
                    }
                }
                // Big vehicles first: they are the hardest to fit.
                Shuffle(sizes, rng);
                sizes.Sort((a, b) => b.len.CompareTo(a.len));

                var occ = new bool[width, height];
                var placed = new List<VehicleSpec>();
                bool ok = true;
                foreach (var (len, color) in sizes)
                {
                    if (!TryPlace(rng, occ, width, height, len, color, out var spec)) { ok = false; break; }
                    placed.Add(spec);
                }
                if (ok) return placed;
            }

            // Fallback that always fits: a single row of cars facing north.
            var fallback = new List<VehicleSpec>();
            for (int i = 0; i < width; i++)
                fallback.Add(new VehicleSpec { rear = new Vector2Int(i, 0), dir = Dirs[0], length = 1, color = i % 2 });
            return fallback;
        }

        static int PickLength(System.Random rng, int level, int left)
        {
            // Trailers and vans grow more common as levels go on.
            float pTrailer = Mathf.Min(0.15f + level * 0.04f, 0.35f);
            float pVan = 0.35f;
            double r = rng.NextDouble();
            int len = r < pTrailer ? 3 : r < pTrailer + pVan ? 2 : 1;
            return Mathf.Min(len, left);
        }

        static bool TryPlace(System.Random rng, bool[,] occ, int w, int h, int len, int color, out VehicleSpec spec)
        {
            for (int t = 0; t < 120; t++)
            {
                var dir = Dirs[rng.Next(4)];
                var rear = new Vector2Int(rng.Next(w), rng.Next(h));
                if (!Fits(occ, w, h, rear, dir, len)) continue;
                var head = rear + dir * (len - 1);
                if (!RayClear(occ, w, h, head, dir)) continue;
                for (int k = 0; k < len; k++) { var c = rear + dir * k; occ[c.x, c.y] = true; }
                spec = new VehicleSpec { rear = rear, dir = dir, length = len, color = color };
                return true;
            }
            spec = default;
            return false;
        }

        static bool Fits(bool[,] occ, int w, int h, Vector2Int rear, Vector2Int dir, int len)
        {
            for (int k = 0; k < len; k++)
            {
                var c = rear + dir * k;
                if (c.x < 0 || c.y < 0 || c.x >= w || c.y >= h || occ[c.x, c.y]) return false;
            }
            return true;
        }

        static bool RayClear(bool[,] occ, int w, int h, Vector2Int head, Vector2Int dir)
        {
            for (var c = head + dir; c.x >= 0 && c.y >= 0 && c.x < w && c.y < h; c += dir)
                if (occ[c.x, c.y]) return false;
            return true;
        }

        static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
