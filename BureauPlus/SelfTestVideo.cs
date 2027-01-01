#if SELFTEST
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
namespace BureauPlus;

/// Petite vidéo du bureau de démonstration (TEST=demo, VIDEO=1) : seule la fenêtre de l'application est filmée, même si d'autres la recouvrent.
public partial class Desk
{
    [DllImport("user32")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f); [DllImport("user32")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr dc); [DllImport("gdi32")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BMI b, uint u, out IntPtr bits, IntPtr s, uint o); [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o); [DllImport("gdi32")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
    [StructLayout(LayoutKind.Sequential)] struct BMI { public int Size, W, H; public short Planes, Bits; public int Comp, Img, X, Y, Used, Imp, C; }
    string filmLog = "";
    const int VW = 1340;   // 720 lignes pour un écran 1920x1080 avec sa barre des tâches
    async Task Film()
    {
        var dir = Path.Combine(Store.Dir, "images"); Directory.CreateDirectory(dir); Native.GetWindowRect(hwnd, out var wr); int w = wr.R - wr.L, h = wr.B - wr.T, vh = (int)(h * (double)VW / w) / 2 * 2;
        var frames = new ConcurrentDictionary<int, (double t, byte[] jpg)>(); bool on = true; var sw = System.Diagnostics.Stopwatch.StartNew(); var work = new BlockingCollection<(int k, double t, byte[] px)>(8);
        var packers = Enumerable.Range(0, 3).Select(_ => Task.Run(() =>
        {
            foreach (var (k, t, px) in work.GetConsumingEnumerable())
            {
                var s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4); var b = new TransformedBitmap(s, new ScaleTransform(VW / (double)w, vh / (double)h)); var e = new JpegBitmapEncoder { QualityLevel = 94 }; e.Frames.Add(BitmapFrame.Create(b)); var ms = new MemoryStream(); e.Save(ms); frames[k] = (t, ms.ToArray());
            }
        })).ToArray();
        var cam = new Thread(() =>
        {
            var sc = GetDC(IntPtr.Zero); var dc = CreateCompatibleDC(sc); var bi = new BMI { Size = 40, W = w, H = -h, Planes = 1, Bits = 32 }; var bmp = CreateDIBSection(dc, ref bi, 0, out var bits, IntPtr.Zero, 0); var old = SelectObject(dc, bmp); int k = 0;
            while (on) { double t = sw.Elapsed.TotalSeconds; PrintWindow(hwnd, dc, 2); var px = new byte[w * h * 4]; Marshal.Copy(bits, px, 0, px.Length); work.Add((k++, t, px)); int rest = (int)((t + 1 / 30.0 - sw.Elapsed.TotalSeconds) * 1000); if (rest > 0) Thread.Sleep(rest); }
            SelectObject(dc, old); DeleteObject(bmp); DeleteDC(dc); ReleaseDC(IntPtr.Zero, sc); work.CompleteAdding();
        }) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
        cam.Start(); await Scenario(); on = false; double total = sw.Elapsed.TotalSeconds; await Task.Run(() => { cam.Join(); Task.WaitAll(packers); });
        var all = frames.OrderBy(f => f.Key).Select(f => f.Value).ToList(); filmLog = $"{all.Count} images en {total:n1} s"; byte[] At(double t) { int lo = 0, hi = all.Count - 1; while (lo < hi) { int mid = (lo + hi + 1) / 2; if (all[mid].t <= t) lo = mid; else hi = mid - 1; } return all[lo].jpg; }
        await Mp4(Path.Combine(dir, "demo.mp4"), VW, vh, total, At); await Task.Run(() => Gif.Write(Path.Combine(dir, "demo.gif"), 720, (int)(vh * 720.0 / VW), total, 10, At));
    }
    static byte[] Pixels(byte[] jpg, int w, int h) { BitmapSource b = BitmapFrame.Create(new MemoryStream(jpg), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); if (b.PixelWidth != w || b.PixelHeight != h) b = new TransformedBitmap(b, new ScaleTransform(w / (double)b.PixelWidth, h / (double)b.PixelHeight)); b = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); var p = new byte[w * h * 4]; b.CopyPixels(p, w * 4, 0); return p; }
    /// BGRA vers NV12, BT.709 en plage vidéo : donné en RVB, l'encodeur de Windows renverse l'image et durcit le contraste.
    static byte[] Nv12(byte[] p, int w, int h)
    {
        var o = new byte[w * h * 3 / 2];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4; double b = p[i], g = p[i + 1], r = p[i + 2]; o[y * w + x] = (byte)(16.5 + .1826 * r + .6142 * g + .0620 * b); if ((x | y) % 2 != 0) continue;
                int i2 = i + w * 4; b = (b + p[i + 4] + p[i2] + p[i2 + 4]) / 4; g = (g + p[i + 5] + p[i2 + 1] + p[i2 + 5]) / 4; r = (r + p[i + 6] + p[i2 + 2] + p[i2 + 6]) / 4; int c = w * h + y / 2 * w + x; o[c] = (byte)(128.5 - .1006 * r - .3386 * g + .4392 * b); o[c + 1] = (byte)(128.5 + .4392 * r - .3989 * g - .0403 * b);
            }
        return o;
    }
    static async Task Mp4(string path, int w, int h, double total, Func<double, byte[]> at)
    {
        const int fps = 30; int k = 0, n = (int)(total * fps); var src = new MediaStreamSource(new VideoStreamDescriptor(VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Nv12, (uint)w, (uint)h))) { BufferTime = TimeSpan.Zero, Duration = TimeSpan.FromSeconds(total) };
        src.Starting += (_, e) => e.Request.SetActualStartPosition(TimeSpan.Zero);
        src.SampleRequested += (_, e) => { if (k >= n) { e.Request.Sample = null; return; } var t = TimeSpan.FromSeconds(k / (double)fps); var s = MediaStreamSample.CreateFromBuffer(Nv12(Pixels(at(t.TotalSeconds), w, h), w, h).AsBuffer(), t); s.Duration = TimeSpan.FromSeconds(1.0 / fps); k++; e.Request.Sample = s; };
        var pr = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p); pr.Audio = null; pr.Video.Width = (uint)w; pr.Video.Height = (uint)h; pr.Video.Bitrate = 3_200_000; pr.Video.FrameRate.Numerator = fps; pr.Video.FrameRate.Denominator = 1;
        var folder = await Windows.Storage.StorageFolder.GetFolderFromPathAsync(Path.GetFullPath(Path.GetDirectoryName(path))); var file = await folder.CreateFileAsync(Path.GetFileName(path), Windows.Storage.CreationCollisionOption.ReplaceExisting); using var o = await file.OpenAsync(Windows.Storage.FileAccessMode.ReadWrite);
        var job = await new MediaTranscoder { HardwareAccelerationEnabled = false }.PrepareMediaStreamSourceTranscodeAsync(src, o, pr); if (!job.CanTranscode) throw new InvalidOperationException("encodage impossible : " + job.FailureReason); await job.TranscodeAsync();
    }

    // ---------- Scénario ----------
    Shape arrow; Point mouse;
    async Task Glide(Point to, int ms = 520)
    {
        var from = mouse; var s = System.Diagnostics.Stopwatch.StartNew(); while (s.ElapsedMilliseconds < ms) { double t = s.ElapsedMilliseconds / (double)ms; t = t * t * (3 - 2 * t); Canvas.SetLeft(arrow, from.X + (to.X - from.X) * t); Canvas.SetTop(arrow, from.Y + (to.Y - from.Y) * t); await Wait(12); }
        mouse = to; Canvas.SetLeft(arrow, to.X); Canvas.SetTop(arrow, to.Y);
    }
    async Task Tap(Point p) { await Glide(p); faking = true; DoDown(root.InputHitTest(p) as DependencyObject, p, 1); await Wait(50); DoUp(p); faking = false; }
    async Task Open_(Item g) { var n = Find<GroupNode>(board).FirstOrDefault(x => x.It == g && x is not Stage && Hit(x) != null); if (n == null) { Go(g); return; } var r = Hit(n).Value; for (int k = 0; k < 9; k++) { var q = new Point(r.X + 30 + k * 8, Math.Min(ActualHeight * .45, r.Y + 200)); if (Up<GroupNode>(root.InputHitTest(q) as DependencyObject) == n && Up<Tile>(root.InputHitTest(q) as DependencyObject) == null) { r = q; break; } } await Tap(r); }
    async Task Scenario()
    {
        var host = new Canvas { IsHitTestVisible = false }; root.Children.Add(host); arrow = new Shape { Data = Geometry.Parse("M0,0 L0,24 L6,18.5 L10,27.5 L14,25.8 L10.2,17 L18,17 Z"), Fill = Brushes.White, Stroke = Brushes.Black, StrokeThickness = 1.4, Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 1, Opacity = .5 } }; host.Children.Add(arrow); mouse = new(ActualWidth * .55, ActualHeight * .7); await Glide(mouse, 30);
        var gs = Board.Groups.Select(g => g.Id).ToList(); Item G(int i) => Store.Find(gs[i]); async Task To(string l) { SetLayout(l); await Wait(1700); }
        await Wait(900); await Open_(G(0)); await Wait(1500); await Open_(G(2)); await Wait(1500); board.Collapse(); await Wait(700);
        var bt = Find<Button>(board.Dock).First(b => b.ToolTip as string == "Widgets"); await Glide(bt.TranslatePoint(new(14, 14), root)); TogglePanel(); await Wait(1700); TogglePanel(); await Wait(500);
        await To("Horizontal"); await Open_(G(1)); await Wait(1500); await To("Carrousel"); await Glide(new(ActualWidth * .6, ActualHeight * .4), 300); for (int i = 0; i < 3; i++) { board.Nav(1, 0); await Wait(1000); }
        await To("Console"); foreach (var i in new[] { 0, 2 }) { Go(G(i)); await Wait(1500); } await To("Mosaïque"); board.Collapse(); await Wait(900); await Open_(G(1)); await Wait(1500); board.Collapse(); await Wait(500); await To("Sections"); await Wait(500);
    }
}

/// GIF animé : palette par image, et seuls les pixels qui changent sont écrits.
static class Gif
{
    public static void Write(string path, int w, int h, double total, int fps, Func<double, byte[]> at)
    {
        using var o = new BinaryWriter(File.Create(path)); o.Write("GIF89a"u8); o.Write((ushort)w); o.Write((ushort)h); o.Write((byte)0x70); o.Write((byte)0); o.Write((byte)0); o.Write(new byte[] { 0x21, 0xFF, 11 }); o.Write("NETSCAPE2.0"u8); o.Write(new byte[] { 3, 1, 0, 0, 0 });
        var shown = new int[w * h]; Array.Fill(shown, -99999); int n = (int)(total * fps); byte[] prev = null; var pend = (data: (byte[])null, delay: 0);
        void Flush() { if (pend.data == null) return; o.Write(new byte[] { 0x21, 0xF9, 4, 5 }); o.Write((ushort)pend.delay); o.Write((byte)255); o.Write((byte)0); o.Write(pend.data); }
        var jpgBefore = (byte[])null;
        for (int f = 0; f < n; f++)
        {
            var jpg = at(f / (double)fps); int d = 100 / fps; if (ReferenceEquals(jpg, jpgBefore)) { pend.delay += d; continue; } jpgBefore = jpg;
            var s = BitmapFrame.Create(new MemoryStream(jpg), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); var b = new FormatConvertedBitmap(new TransformedBitmap(s, new ScaleTransform(w / (double)s.PixelWidth, h / (double)s.PixelHeight)), PixelFormats.Bgr32, null, 0); var px = new byte[w * h * 4]; b.CopyPixels(px, w * 4, 0);
            var ch = new bool[w * h]; int x0 = w, y0 = h, x1 = -1, y1 = -1, cnt = 0;
            for (int i = 0; i < w * h; i++) { int c = shown[i]; if (c >= 0 && Math.Abs(px[i * 4] - (c & 255)) + Math.Abs(px[i * 4 + 1] - (c >> 8 & 255)) + Math.Abs(px[i * 4 + 2] - (c >> 16 & 255)) < 11) continue; ch[i] = true; cnt++; int x = i % w, y = i / w; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            if (cnt < 12) { pend.delay += d; continue; }
            var hist = new Dictionary<int, (long b, long g, long r, int n)>(); for (int i = 0; i < w * h; i++) if (ch[i]) { int key = px[i * 4] >> 3 | px[i * 4 + 1] >> 3 << 5 | px[i * 4 + 2] >> 3 << 10; hist.TryGetValue(key, out var v); hist[key] = (v.b + px[i * 4], v.g + px[i * 4 + 1], v.r + px[i * 4 + 2], v.n + 1); }
            var pal = Cut(hist); var lut = new short[32768]; Array.Fill(lut, (short)-1); int iw = x1 - x0 + 1, ih = y1 - y0 + 1; var idx = new byte[iw * ih];
            for (int y = 0; y < ih; y++) for (int x = 0; x < iw; x++)
                {
                    int i = (y + y0) * w + x + x0; if (!ch[i]) { idx[y * iw + x] = 255; continue; } int key = px[i * 4] >> 3 | px[i * 4 + 1] >> 3 << 5 | px[i * 4 + 2] >> 3 << 10; int p = lut[key];
                    if (p < 0) { int best = int.MaxValue; for (int q = 0; q < pal.Count; q++) { int db = px[i * 4] - (pal[q] & 255), dg = px[i * 4 + 1] - (pal[q] >> 8 & 255), dr = px[i * 4 + 2] - (pal[q] >> 16); int e = db * db * 2 + dg * dg * 4 + dr * dr * 3; if (e < best) { best = e; p = q; } } lut[key] = (short)p; }
                    idx[y * iw + x] = (byte)p; shown[i] = pal[p];
                }
            Flush(); var ms = new MemoryStream(); var m = new BinaryWriter(ms); m.Write((byte)0x2C); m.Write((ushort)x0); m.Write((ushort)y0); m.Write((ushort)iw); m.Write((ushort)ih); m.Write((byte)0x87); for (int q = 0; q < 256; q++) { int c = q < pal.Count ? pal[q] : 0; m.Write((byte)(c >> 16)); m.Write((byte)(c >> 8)); m.Write((byte)c); } Lzw(m, idx); pend = (ms.ToArray(), d);
        }
        Flush(); o.Write((byte)0x3B);
    }
    /// Coupe médiane : 255 couleurs au plus, la dernière place sert de transparence.
    static List<int> Cut(Dictionary<int, (long b, long g, long r, int n)> hist)
    {
        var boxes = new List<List<(int b, int g, int r, int n)>> { hist.Values.Select(v => ((int)(v.b / v.n), (int)(v.g / v.n), (int)(v.r / v.n), v.n)).ToList() };
        (double score, int axis) Rate(List<(int b, int g, int r, int n)> l) { if (l.Count < 2) return (-1, 0); int a = l.Max(c => c.b) - l.Min(c => c.b), b = l.Max(c => c.g) - l.Min(c => c.g), c2 = l.Max(c => c.r) - l.Min(c => c.r); int ax = b >= a && b >= c2 ? 1 : c2 >= a ? 2 : 0; return (Math.Max(a, Math.Max(b, c2)) * Math.Sqrt(l.Sum(c => (double)c.n)), ax); }
        var rate = new List<(double score, int axis)> { Rate(boxes[0]) };
        while (boxes.Count < 255) { int k = 0; for (int i = 1; i < boxes.Count; i++) if (rate[i].score > rate[k].score) k = i; if (rate[k].score <= 0) break; var l = (rate[k].axis switch { 0 => boxes[k].OrderBy(c => c.b), 1 => boxes[k].OrderBy(c => c.g), _ => boxes[k].OrderBy(c => c.r) }).ToList(); long half = l.Sum(c => (long)c.n) / 2, acc = 0; int at = 0; while (at < l.Count - 1 && acc + l[at].n <= half) acc += l[at++].n; at = Math.Clamp(at, 1, l.Count - 1); boxes[k] = l.Take(at).ToList(); boxes.Add(l.Skip(at).ToList()); rate[k] = Rate(boxes[k]); rate.Add(Rate(boxes[^1])); }
        return boxes.Select(l => { long n = l.Sum(c => (long)c.n); return (int)(l.Sum(c => (long)c.b * c.n) / n) | (int)(l.Sum(c => (long)c.g * c.n) / n) << 8 | (int)(l.Sum(c => (long)c.r * c.n) / n) << 16; }).ToList();
    }
    static void Lzw(BinaryWriter o, byte[] d)
    {
        o.Write((byte)8); var block = new byte[255]; int used = 0; uint buf = 0; int bits = 0; void Byte(byte b) { block[used++] = b; if (used == 255) { o.Write((byte)255); o.Write(block); used = 0; } } void Code(int c, int size) { buf |= (uint)c << bits; bits += size; while (bits >= 8) { Byte((byte)buf); buf >>= 8; bits -= 8; } }
        var dict = new Dictionary<int, int>(5000); int next = 258, sz = 9; Code(256, sz); int cur = d[0];
        for (int i = 1; i < d.Length; i++) { int k = cur << 8 | d[i]; if (dict.TryGetValue(k, out var c)) { cur = c; continue; } Code(cur, sz); if (next < 4096) { if (next == 1 << sz) sz++; dict[k] = next++; } else { Code(256, sz); dict.Clear(); next = 258; sz = 9; } cur = d[i]; }
        Code(cur, sz); Code(257, sz); if (bits > 0) Byte((byte)buf); if (used > 0) { o.Write((byte)used); o.Write(block, 0, used); } o.Write((byte)0);
    }
}
#endif
