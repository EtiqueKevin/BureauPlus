using System.Collections.Concurrent;
using System.Threading;
namespace BureauPlus;

public class IconData { public BitmapSource Bmp; public bool Square; public Color Dom = Colors.SlateGray; }

/// Chargement asynchrone et mise en cache des icônes, sur un thread STA dédié.
public static class Icons
{
    static readonly Dictionary<string, IconData> cache = new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, List<Action<IconData>>> waiting = new(StringComparer.OrdinalIgnoreCase);
    static readonly BlockingCollection<(string key, bool image)> queue = new();
    static readonly Dictionary<(IconData, string, string), BitmapSource> filtered = new();
    static readonly string[] thumbs = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".heic", ".mp4", ".mkv", ".avi", ".mov", ".webm" };

    static Icons()
    {
        var ui = Application.Current.Dispatcher;
        var t = new Thread(() =>
        {
            foreach (var (key, image) in queue.GetConsumingEnumerable())
            {
                IconData d = null;
                try { d = image ? FromFile(key[4..]) : FromDisk(key) ?? Extract(key); } catch { }
                ui.BeginInvoke(() =>
                {
                    if (d != null) cache[key] = d;
                    if (waiting.Remove(key, out var l) && d != null) foreach (var a in l) a(d);
                    if (waiting.Count == 0) Timing.Mark("toutes les icônes chargées");
                });
            }
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

#if SELFTEST
    public static readonly Dictionary<string, string> Fake = new();   // bureau de démonstration : raccourci, image inventée
#endif
    public static void Load(string path, bool image, Action<IconData> ready)
    {
#if SELFTEST
        if (!image && path != null && Fake.TryGetValue(path, out var fake)) { path = fake; image = true; }
#endif
        var key = image ? "img|" + path : path;
        if (cache.TryGetValue(key, out var d)) { ready(d); return; }
        if (waiting.TryGetValue(key, out var l)) { l.Add(ready); return; }
        waiting[key] = new() { ready };
        queue.Add((key, image));
    }
    public static void Forget(string path) { if (path != null) cache.Remove(path); }
    public static void ForgetAll(bool disk = false) { cache.Clear(); filtered.Clear(); if (disk) try { Directory.Delete(CacheDir, true); } catch { } }

    static IconData FromFile(string p)
    {
        var b = new BitmapImage();
        b.BeginInit(); b.UriSource = new Uri(p); b.CacheOption = BitmapCacheOption.OnLoad;
        b.CreateOptions = BitmapCreateOptions.IgnoreImageCache; b.DecodePixelWidth = 384; b.EndInit(); b.Freeze();
        return new IconData { Bmp = b, Dom = Dominant(b) };
    }
    // Cache disque : au démarrage de Windows, extraire chaque icône d'un disque très sollicité est lent.
    static string CacheDir => Path.Combine(Store.Dir, "cache");
    static string CacheFile(string p)
    {
        if (p.StartsWith("::")) return null;   // la corbeille change selon son contenu
        var id = p.ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(p).Ticks;
        return Path.Combine(CacheDir, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(id)))[..24] + ".ico1");
    }
    static IconData FromDisk(string p)
    {
        var f = CacheFile(p); if (f == null || !File.Exists(f)) return null;
        if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalDays > 7) return null;   // rafraîchi chaque semaine (et par F5)
        var b = File.ReadAllBytes(f); int w = BitConverter.ToInt32(b, 0), h = BitConverter.ToInt32(b, 4);
        if (w <= 0 || h <= 0 || b.Length != 12 + w * h * 4) return null;
        var s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, b[12..], w * 4); s.Freeze();
        return new IconData { Bmp = s, Dom = Color.FromRgb(b[8], b[9], b[10]), Square = b[11] == 1 };
    }
    static IconData Extract(string p)
    {
        var d = FromShell(p); var f = d == null ? null : CacheFile(p); if (f == null) return d;
        try
        {
            int w = d.Bmp.PixelWidth, h = d.Bmp.PixelHeight; var b = new byte[12 + w * h * 4];
            BitConverter.GetBytes(w).CopyTo(b, 0); BitConverter.GetBytes(h).CopyTo(b, 4); b[8] = d.Dom.R; b[9] = d.Dom.G; b[10] = d.Dom.B; b[11] = (byte)(d.Square ? 1 : 0);
            d.Bmp.CopyPixels(new Int32Rect(0, 0, w, h), b, w * 4, 12);
            Directory.CreateDirectory(CacheDir); File.WriteAllBytes(f + ".tmp", b); File.Move(f + ".tmp", f, true);
        }
        catch (IOException) { }
        return d;
    }
    static IconData FromShell(string p)
    {
        var r = Native.ShellImage(p, thumbs.Contains(Path.GetExtension(p).ToLowerInvariant()));
        if (r == null) return null;
        var (px, w, h) = r.Value;
        int x0 = w, y0 = h, x1 = -1, y1 = -1; bool alpha = false;
        for (int i = 3; i < px.Length; i += 4) if (px[i] != 0) { alpha = true; break; }
        if (!alpha) for (int i = 3; i < px.Length; i += 4) px[i] = 255;
        // Rogne les marges transparentes : toutes les icônes ont ainsi la même taille visuelle.
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            if (px[(y * w + x) * 4 + 3] > 12) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
        if (x1 < 0) return null;
        TrimFrame(px, w, ref x0, ref y0, ref x1, ref y1);
        BitmapSource b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4);
        var c = new CroppedBitmap(b, new Int32Rect(x0, y0, x1 - x0 + 1, y1 - y0 + 1));
        var res = new WriteableBitmap(c); res.Freeze();
        bool Solid(int x, int y) => px[(y * w + x) * 4 + 3] > 200;
        return new IconData { Bmp = res, Dom = Dominant(res), Square = Solid(x0, y0) && Solid(x1, y0) && Solid(x0, y1) && Solid(x1, y1) };
    }

    /// Windows place les petites icônes (32-48 px) au centre d'un cadre de 256 px : on ne garde que l'icône.
    static void TrimFrame(byte[] px, int w, ref int x0, ref int y0, ref int x1, ref int y1)
    {
        int cw = x1 - x0 + 1, ch = y1 - y0 + 1; if (cw < 200 || ch < 200) return;
        int edge = 6, a0 = int.MaxValue, b0 = int.MaxValue, a1 = -1, b1 = -1;
        for (int y = y0 + edge; y <= y1 - edge; y++) for (int x = x0 + edge; x <= x1 - edge; x++)
            if (px[(y * w + x) * 4 + 3] > 12) { a0 = Math.Min(a0, x); a1 = Math.Max(a1, x); b0 = Math.Min(b0, y); b1 = Math.Max(b1, y); }
        if (a1 < 0 || a1 - a0 > cw * .55 || b1 - b0 > ch * .55) return;
        x0 = a0; y0 = b0; x1 = a1; y1 = b1;
    }

    static byte[] Pixels(BitmapSource s, out int w, out int h)
    {
        if (s.Format != PixelFormats.Bgra32) s = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0);
        w = s.PixelWidth; h = s.PixelHeight;
        var p = new byte[w * h * 4]; s.CopyPixels(p, w * 4, 0); return p;
    }

    /// Couleur dominante : teinte la plus présente, pondérée par la saturation.
    public static Color Dominant(BitmapSource s)
    {
        var p = Pixels(s, out int w, out int h);
        var bins = new double[24, 4]; double gr = 0, gg = 0, gb = 0, gn = 0;
        int step = Math.Max(1, w * h / 8000);
        for (int i = 0; i < w * h; i += step)
        {
            int o = i * 4; if (p[o + 3] < 128) continue;
            double b = p[o], g = p[o + 1], r = p[o + 2], mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn;
            gr += r; gg += g; gb += b; gn++;
            if (d < 25 || mx < 40) continue;
            double hue = mx == r ? (g - b) / d + 6 : mx == g ? (b - r) / d + 2 : (r - g) / d + 4;
            int k = (int)(hue % 6 * 4) % 24; double wt = d / mx * mx / 255;
            bins[k, 0] += r * wt; bins[k, 1] += g * wt; bins[k, 2] += b * wt; bins[k, 3] += wt;
        }
        int best = 0; for (int k = 1; k < 24; k++) if (bins[k, 3] > bins[best, 3]) best = k;
        double n = bins[best, 3];
        if (n > gn * 0.03 && n > 0) return Color.FromRgb((byte)(bins[best, 0] / n), (byte)(bins[best, 1] / n), (byte)(bins[best, 2] / n));
        return gn > 0 ? Color.FromRgb((byte)(gr / gn), (byte)(gg / gn), (byte)(gb / gn)) : Colors.SlateGray;
    }

    public static BitmapSource Filtered(IconData d, string mode, string color)
    {
        if (mode == "Aucun") return d.Bmp;
        if (mode == "Noir et blanc") color = "";
        if (filtered.TryGetValue((d, mode, color), out var r)) return r;
        if (filtered.Count > 400) filtered.Clear();
        var p = Pixels(d.Bmp, out int w, out int h);
        var c = color == "" ? Colors.White : Look.C(color);
        for (int i = 0; i < p.Length; i += 4)
        {
            double l = (p[i] * .114 + p[i + 1] * .587 + p[i + 2] * .299) / 255;
            if (mode == "Noir et blanc") { p[i] = p[i + 1] = p[i + 2] = (byte)(l * 255); continue; }
            // Teinte : sombre -> couleur -> clair
            p[i] = Ramp(c.B, l); p[i + 1] = Ramp(c.G, l); p[i + 2] = Ramp(c.R, l);
        }
        var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, p, w * 4); b.Freeze();
        return filtered[(d, mode, color)] = b;
    }
    static byte Ramp(byte c, double l) => (byte)(l < .5 ? c * (.25 + 1.5 * l) : c + (255 - c) * (l - .5) * 1.8);
}
