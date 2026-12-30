using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
namespace BureauPlus;

/// Vignettes venues d'Internet, gardées en mémoire (une centaine au plus).
public static class Pics
{
    static readonly Dictionary<string, BitmapSource> cache = new();
    public static async void Load(string url, int height, Action<BitmapSource> done)
    {
        if (string.IsNullOrEmpty(url)) return; if (cache.TryGetValue(url, out var c)) { done(c); return; }
        try
        {
            var b = await Net.Get(url); var img = await Task.Run(() => { var i = new BitmapImage(); i.BeginInit(); i.StreamSource = new MemoryStream(b); i.CacheOption = BitmapCacheOption.OnLoad; i.DecodePixelHeight = height; i.EndInit(); i.Freeze(); return (BitmapSource)i; });
            if (cache.Count > 100) cache.Clear(); cache[url] = img; done(img);
        }
        catch { }   // sans vignette, le texte suffit
    }
}

// ---------- Jeux offerts par Epic ----------
public class EpicFeed : Feed
{
    public EpicFeed() : base(3600) { }
    public record Gift(string Title, string Image, string Url, DateTime From, DateTime To) { public bool Now => From <= DateTime.Now && DateTime.Now < To; } public List<Gift> Items = new(); public bool Ready;
    protected override async Task Load() { Items = Parse(await Net.Get("https://store-site-backend-static.ak.epicgames.com/freeGamesPromotions?locale=fr&country=FR&allowCountries=FR"), DateTime.Now); Ready = true; }
    static string S(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    static IEnumerable<JsonElement> A(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : Enumerable.Empty<JsonElement>();
    public static List<Gift> Parse(byte[] json, DateTime now)
    {
        using var j = JsonDocument.Parse(json); var res = new List<Gift>();
        foreach (var e in A(j.RootElement.GetProperty("data").GetProperty("Catalog").GetProperty("searchStore"), "elements"))
        {
            if (!e.TryGetProperty("promotions", out var pr)) continue;
            foreach (var o in A(pr, "promotionalOffers").Concat(A(pr, "upcomingPromotionalOffers")).SelectMany(x => A(x, "promotionalOffers")))
            {
                if (!(o.TryGetProperty("discountSetting", out var d) && d.TryGetProperty("discountPercentage", out var pc) && pc.ValueKind == JsonValueKind.Number && pc.GetInt32() == 0)) continue;   // 0 = gratuit chez Epic
                if (!DateTimeOffset.TryParse(S(o, "startDate"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var a) || !DateTimeOffset.TryParse(S(o, "endDate"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var z) || z.LocalDateTime <= now) continue;
                var img = A(e, "keyImages").OrderBy(x => S(x, "type") switch { "Thumbnail" => 0, "OfferImageTall" => 1, "DieselStoreFrontTall" => 2, _ => 3 }).Select(x => S(x, "url")).FirstOrDefault(Net.IsHttps); if (img != null && !img.Contains('?')) img += "?h=240&w=180&resize=1&quality=medium";
                var slug = e.TryGetProperty("catalogNs", out var ns) ? A(ns, "mappings").Select(x => S(x, "pageSlug")).FirstOrDefault(x => x != null) : null; slug ??= A(e, "offerMappings").Select(x => S(x, "pageSlug")).FirstOrDefault(x => x != null);
                res.Add(new(S(e, "title") ?? "Jeu surprise", img, "https://store.epicgames.com/fr/" + (slug == null ? "free-games" : "p/" + Uri.EscapeDataString(slug)), a.LocalDateTime, z.LocalDateTime)); break;
            }
        }
        return res.OrderBy(g => g.From <= now ? 0 : 1).ThenBy(g => g.From).ThenBy(g => g.To).ToList();
    }
}

// ---------- Promotions Steam et joueurs en ligne ----------
public class DealsFeed : Feed
{
    public DealsFeed() : base(3600) { }
    public record Deal(int Id, string Name, int Percent, string Price, string Image); public List<Deal> Items = new();
    protected override async Task Load()
    {
        using var j = JsonDocument.Parse(await Net.Get("https://store.steampowered.com/api/featuredcategories/?cc=fr&l=french"));
        Items = j.RootElement.GetProperty("specials").GetProperty("items").EnumerateArray().Where(x => x.GetProperty("discounted").GetBoolean() && x.TryGetProperty("type", out var t) && t.GetInt32() == 0)
            .Select(x => new Deal(x.GetProperty("id").GetInt32(), x.GetProperty("name").GetString(), x.GetProperty("discount_percent").GetInt32(), (x.GetProperty("final_price").GetInt32() / 100.0).ToString("0.00", new CultureInfo("fr-FR")) + " €", x.GetProperty("small_capsule_image").GetString())).DistinctBy(x => x.Id).Take(12).ToList();
    }
}
public class PlayersFeed : Feed
{
    public PlayersFeed() : base(300) { }
    public List<(Steam.Game game, int count)> Items = new(); public bool Ready;
    protected override async Task Load()
    {
        await Task.Run(Steam.Read); var l = await Task.WhenAll(Steam.Recent.Select(async g =>
        {
            try { using var j = JsonDocument.Parse(await Net.Get("https://api.steampowered.com/ISteamUserStats/GetNumberOfCurrentPlayers/v1/?appid=" + g.Id)); return (g, j.RootElement.GetProperty("response").TryGetProperty("player_count", out var n) ? n.GetInt32() : -1); } catch (Oops) { return (g, -1); }
        }));
        Items = l.Where(x => x.Item2 >= 0).OrderByDescending(x => x.Item2).ToList(); Ready = true;
    }
}

// ---------- Volume général et par application ----------
/// Toujours utilisé hors du thread d'affichage : ces objets Windows ne supportent pas d'en changer.
public class VolumeFeed : Feed
{
    public VolumeFeed() : base(3) { }
    public class App { public string Name; public double Level; public bool Mute, Active; internal List<ISimpleAudioVolume> Parts = new(); }
    public double Level; public bool Mute; public List<App> Apps = new(); IAudioEndpointVolume master; static Guid none;
    protected override async Task Load()
    {
        var (m, lv, mu, apps) = await Task.Run(Read); master = m; Level = lv; Mute = mu; Apps = apps;
    }
    static (IAudioEndpointVolume, double, bool, List<App>) Read()
    {
        var en = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))); IMMDevice dev;
        try { en.GetDefaultAudioEndpoint(0, 1, out dev); } catch (COMException) { throw new Oops("Aucune sortie audio"); }
        var iv = typeof(IAudioEndpointVolume).GUID; dev.Activate(ref iv, 23, IntPtr.Zero, out var o); var m = (IAudioEndpointVolume)o; m.GetMasterVolumeLevelScalar(out var lv); m.GetMute(out var mu);
        var im = typeof(IAudioSessionManager2).GUID; dev.Activate(ref im, 23, IntPtr.Zero, out o); ((IAudioSessionManager2)o).GetSessionEnumerator(out var list); list.GetCount(out int n); var apps = new Dictionary<string, App>();
        for (int i = 0; i < n; i++)
            try
            {
                list.GetSession(i, out var s); var c = (IAudioSessionControl2)s; c.GetState(out int st); c.GetProcessId(out uint pid); if (st == 2 || pid == 0) continue; string name; using (var p = Process.GetProcessById((int)pid)) name = p.ProcessName;
                var v = (ISimpleAudioVolume)s; if (!apps.TryGetValue(name, out var a)) { v.GetMasterVolume(out var l); v.GetMute(out var q); apps[name] = a = new App { Name = char.ToUpper(name[0]) + name[1..], Level = l, Mute = q }; } a.Active |= st == 1; a.Parts.Add(v);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or COMException or InvalidCastException) { }   // application fermée entre-temps
        return (m, lv, mu, apps.Values.OrderByDescending(a => a.Active).ThenBy(a => a.Name).Take(5).ToList());
    }
    public void Set(App a, double v) { v = Math.Clamp(v, 0, 1); if (a == null) { Level = v; var m = master; Run(() => m?.SetMasterVolumeLevelScalar((float)v, ref none)); } else { a.Level = v; Run(() => { foreach (var p in a.Parts) p.SetMasterVolume((float)v, ref none); }); } }
    public void Toggle(App a) { if (a == null) { bool q = Mute = !Mute; var m = master; Run(() => m?.SetMute(q, ref none)); } else { bool q = a.Mute = !a.Mute; Run(() => { foreach (var p in a.Parts) p.SetMute(q, ref none); }); } }
    static Task last = Task.CompletedTask; static void Run(Action a) => last = last.ContinueWith(_ => { try { a(); } catch { } }, TaskScheduler.Default);
}
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDeviceEnumerator { void EnumAudioEndpoints(int flow, int mask, out IntPtr l); void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDevice { void Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume
{
    void Reg(IntPtr p); void Unreg(IntPtr p); void GetChannelCount(out uint n); void SetMasterVolumeLevel(float v, ref Guid g); void SetMasterVolumeLevelScalar(float v, ref Guid g); void GetMasterVolumeLevel(out float v); void GetMasterVolumeLevelScalar(out float v);
    void SetChannelVolumeLevel(uint c, float v, ref Guid g); void SetChannelVolumeLevelScalar(uint c, float v, ref Guid g); void GetChannelVolumeLevel(uint c, out float v); void GetChannelVolumeLevelScalar(uint c, out float v); void SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g); void GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}
[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioSessionManager2 { void A(IntPtr g, uint f, out IntPtr c); void B(IntPtr g, uint f, out IntPtr v); void GetSessionEnumerator(out IAudioSessionEnumerator e); }
[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioSessionEnumerator { void GetCount(out int n); void GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
[ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionControl2 { void GetState(out int s); void C1(out IntPtr p); void C2(IntPtr p, IntPtr g); void C3(out IntPtr p); void C4(IntPtr p, IntPtr g); void C5(out Guid g); void C6(IntPtr p, IntPtr g); void C7(IntPtr p); void C8(IntPtr p); void C9(out IntPtr p); void C10(out IntPtr p); void GetProcessId(out uint pid); }
[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISimpleAudioVolume { void SetMasterVolume(float v, ref Guid g); void GetMasterVolume(out float v); void SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g); void GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }

/// Minuteur : continue même si le widget n'est plus affiché.
public static class Countdowns
{
    public class One { public TimeSpan Left, Total; public DateTime? End; public TimeSpan Now => End is { } e ? (e > DateTime.Now ? e - DateTime.Now : TimeSpan.Zero) : Left; }
    static readonly Dictionary<string, One> all = new(); static readonly DispatcherTimer t = new() { Interval = TimeSpan.FromMilliseconds(500) }; public static event Action Ticked;
    static Countdowns() => t.Tick += (_, _) => { foreach (var o in all.Values) if (o.End is { } e && e <= DateTime.Now) { o.End = null; o.Left = o.Total; global::BureauPlus.App.Notify("Minuteur", "C'est l'heure !"); } if (!all.Values.Any(o => o.End != null)) t.Stop(); Ticked?.Invoke(); };
    public static One Of(string id) => all.TryGetValue(id, out var o) ? o : all[id] = new() { Left = TimeSpan.FromMinutes(25), Total = TimeSpan.FromMinutes(25) };
    public static void Set(One o, int minutes) { o.Total = o.Left = TimeSpan.FromMinutes(minutes); o.End = null; Ticked?.Invoke(); }
    public static void Toggle(One o) { if (o.End != null) { o.Left = o.Now; o.End = null; } else { o.End = DateTime.Now + o.Left; t.Start(); } Ticked?.Invoke(); }
}
