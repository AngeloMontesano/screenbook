using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace ScreenshotDashboard
{
    // Finds screenshots that look the same: a 256-bit gradient hash (16x16 dHash) of each thumbnail,
    // compared by Hamming distance. Hashes are cached per file (path, size, write time).
    public sealed class DuplicateFinder
    {
        const int Side = 16;
        const int Words = Side * Side / 64;

        readonly App app;
        readonly object gate = new object();
        Dictionary<string, string> cache;

        static string CacheFile { get { return Path.Combine(Paths.Local, "image-hashes.json"); } }

        public DuplicateFinder(App app) { this.app = app; }

        sealed class Item
        {
            public string Id;
            public ulong[] Hash;
            public double Aspect;
        }

        // similar = false: practically identical; true: also small differences (a changed line of text).
        public List<List<string>> Find(bool similar)
        {
            lock (gate)
            {
                LoadCache();
                var seen = new HashSet<string>();
                var items = new List<Item>();
                bool dirty = false;
                foreach (var shot in app.Library.Snapshot())
                {
                    try
                    {
                        if (string.IsNullOrEmpty(shot.FilePath) || !File.Exists(shot.FilePath)) continue;
                        var fi = new FileInfo(shot.FilePath);
                        string key = shot.FilePath.ToLowerInvariant() + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
                        seen.Add(key);
                        string hex;
                        if (!cache.TryGetValue(key, out hex))
                        {
                            string source = app.Library.ThumbnailFile(shot) ?? shot.FilePath;
                            hex = ToHex(Hash(source));
                            cache[key] = hex;
                            dirty = true;
                        }
                        double aspect = shot.Height > 0 ? shot.Width / (double)shot.Height : 0;
                        items.Add(new Item { Id = shot.Id, Hash = FromHex(hex), Aspect = aspect });
                    }
                    catch (Exception ex) { Errors.Log(ex, "Hashing " + shot.FilePath); }
                }
                foreach (string stale in cache.Keys.Where(k => !seen.Contains(k)).ToList())
                {
                    cache.Remove(stale);
                    dirty = true;
                }
                if (dirty) SaveCache();
                return Group(items, similar ? 14 : 3);
            }
        }

        // Complete-link: an image joins a group only if it is close to every member. Plain chaining would put
        // A and C together because A~B and B~C, e.g. consecutive steps of a scroll or click sequence,
        // and "mark duplicates" would then select clearly different images for deletion.
        static List<List<string>> Group(List<Item> items, int maxDistance)
        {
            var groups = new List<List<int>>();
            for (int i = 0; i < items.Count; i++)
            {
                List<int> home = null;
                foreach (var g in groups)
                {
                    if (g.All(j => Close(items[i], items[j], maxDistance))) { home = g; break; }
                }
                if (home != null) home.Add(i);
                else groups.Add(new List<int> { i });
            }
            return groups
                .Where(g => g.Count > 1)
                .Select(g => g.Select(i => items[i].Id).ToList())
                .OrderByDescending(g => g.Count)
                .ToList();
        }

        static bool Close(Item x, Item y, int maxDistance)
        {
            double a = x.Aspect, b = y.Aspect;
            if (a > 0 && b > 0 && Math.Abs(a - b) / Math.Max(a, b) > 0.02) return false;
            return Distance(x.Hash, y.Hash, maxDistance) <= maxDistance;
        }

        static int Distance(ulong[] a, ulong[] b, int stopAbove)
        {
            int d = 0;
            for (int k = 0; k < Words && d <= stopAbove; k++)
            {
                ulong x = a[k] ^ b[k];
                while (x != 0) { x &= x - 1; d++; }
            }
            return d;
        }

        // Grey (Side+1) x Side image; each bit says whether a pixel is brighter than its right neighbour.
        static ulong[] Hash(string path)
        {
            var bits = new ulong[Words];
            using (var src = Imaging.Load(path))
            using (var small = new Bitmap(Side + 1, Side, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(small))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(src, new Rectangle(0, 0, Side + 1, Side));
                }
                int bit = 0;
                for (int y = 0; y < Side; y++)
                {
                    double prev = Luma(small.GetPixel(0, y));
                    for (int x = 1; x <= Side; x++, bit++)
                    {
                        double cur = Luma(small.GetPixel(x, y));
                        if (prev > cur) bits[bit / 64] |= 1UL << (bit % 64);
                        prev = cur;
                    }
                }
            }
            return bits;
        }

        static double Luma(Color c) { return 0.299 * c.R + 0.587 * c.G + 0.114 * c.B; }

        static string ToHex(ulong[] h) { return string.Concat(h.Select(w => w.ToString("x16"))); }

        static ulong[] FromHex(string s)
        {
            var h = new ulong[Words];
            for (int k = 0; k < Words && (k + 1) * 16 <= s.Length; k++)
                h[k] = Convert.ToUInt64(s.Substring(k * 16, 16), 16);
            return h;
        }

        void LoadCache()
        {
            if (cache != null) return;
            cache = new Dictionary<string, string>();
            try
            {
                if (!File.Exists(CacheFile)) return;
                var raw = Json.Parse(File.ReadAllText(CacheFile)) as Dictionary<string, object>;
                if (raw == null) return;
                foreach (var kv in raw) if (kv.Value is string) cache[kv.Key] = (string)kv.Value;
            }
            catch (Exception ex) { Errors.Log(ex, "Loading image hashes"); }
        }

        void SaveCache()
        {
            try { Json.WriteAtomic(CacheFile, Json.Serialize(cache)); }
            catch (Exception ex) { Errors.Log(ex, "Saving image hashes"); }
        }
    }
}
