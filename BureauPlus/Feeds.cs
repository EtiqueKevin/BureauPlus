using System.Globalization;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;
using Windows.Media.Control;
namespace BureauPlus;

/// Jetons et liens privés : chiffrés par Windows pour ce compte utilisateur, dans un fichier à part.
/// Ils ne passent jamais par config.json, donc jamais dans les sauvegardes de bureau ni dans un thème exporté.
public static class Secrets
{
    static string FilePath => Path.Combine(Store.Dir, "secrets.dat"); static readonly byte[] Salt = Encoding.UTF8.GetBytes("BureauPlus.v1"); static Dictionary<string, string> all;
    static Dictionary<string, string> All()
    {
        if (all != null) return all;
        try { all = JsonSerializer.Deserialize<Dictionary<string, string>>(ProtectedData.Unprotect(File.ReadAllBytes(FilePath), Salt, DataProtectionScope.CurrentUser)); } catch { }
        return all ??= new();
    }
    public static string Get(string k) => All().TryGetValue(k, out var v) ? v : null;
    public static bool Has(string k) => !string.IsNullOrEmpty(Get(k));
    public static void Set(string k, string v)
    {
        if (string.IsNullOrWhiteSpace(v)) All().Remove(k); else All()[k] = v.Trim();
        if (All().Count == 0) { File.Delete(FilePath); return; }
        File.WriteAllBytes(FilePath, ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(all), Salt, DataProtectionScope.CurrentUser));
    }
}

/// Tous les accès à Internet passent ici : HTTPS seulement, durée et taille limitées, pas de cookies.
public static class Net
{
    const int MaxBytes = 4 << 20;
    static readonly HttpClient web = Make(true), api = Make(false);
    static HttpClient Make(bool redirect)
    {
        var c = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = redirect, MaxAutomaticRedirections = 3, UseCookies = false, AutomaticDecompression = System.Net.DecompressionMethods.All, PooledConnectionLifetime = TimeSpan.FromMinutes(10) }) { Timeout = TimeSpan.FromSeconds(12) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("BureauPlus"); return c;
    }
    public static bool IsHttps(string u) => Uri.TryCreate(u, UriKind.Absolute, out var x) && x.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(x.UserInfo);
    public static async Task<byte[]> Get(string url)
    {
        if (!IsHttps(url)) throw new Oops("Adresse https:// attendue"); using var r = await web.GetAsync(url, HttpCompletionOption.ResponseHeadersRead); return await Read(r);
    }
    /// Le jeton n'est envoyé qu'à api.github.com, et jamais après une redirection.
    public static async Task<JsonDocument> GitHub(string path, object body, string token)
    {
        using var q = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, "https://api.github.com/" + path); q.Headers.Accept.ParseAdd("application/vnd.github+json");
        if (token != null) q.Headers.Authorization = new("Bearer", token); if (body != null) q.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        using var r = await api.SendAsync(q, HttpCompletionOption.ResponseHeadersRead); if ((int)r.StatusCode == 401) throw new Oops("Jeton GitHub refusé ou expiré"); if ((int)r.StatusCode is 403 or 429) throw new Oops("Limite GitHub atteinte, nouvel essai plus tard"); return JsonDocument.Parse(await Read(r));
    }
    static async Task<byte[]> Read(HttpResponseMessage r)
    {
        if (!r.IsSuccessStatusCode) throw new Oops("Réponse " + (int)r.StatusCode); using var s = await r.Content.ReadAsStreamAsync(); using var m = new MemoryStream(); var b = new byte[16384]; int n;
        using var limit = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(15)); while ((n = await s.ReadAsync(b, limit.Token)) > 0) { m.Write(b, 0, n); if (m.Length > MaxBytes) throw new Oops("Réponse trop grosse"); }
        return m.ToArray();
    }
    /// Ouvre un lien reçu d'Internet : http(s) uniquement, jamais un programme ou un fichier.
    public static void Open(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp)) try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true })?.Dispose(); } catch { }
    }
}
/// Erreur à montrer telle quelle à l'utilisateur.
public class Oops : Exception { public Oops(string m) : base(m) { } }

/// Une source de données. Elle ne travaille que si un widget l'affiche et que le bureau est visible.
public abstract class Feed
{
    static readonly List<Feed> every = new();
    /// Le bureau redevient visible : ce qui est périmé se met à jour.
    public static void Wake() { foreach (var f in every) if (f.users > 0 && DateTime.Now - f.last >= f.timer.Interval) f.Tick(); }
#if SELFTEST
    public static bool Frozen = Desk.Demo;   // captures de démonstration : aucune donnée réelle
#endif
    readonly DispatcherTimer timer; int users; DateTime last; bool busy; event Action Changed; public string Error { get; private set; }
    protected Feed(double seconds) { timer = new() { Interval = TimeSpan.FromSeconds(seconds) }; timer.Tick += (_, _) => Tick(); every.Add(this); }
    public void Attach(FrameworkElement e, Action update)
    {
        bool on = false; update();
        e.Loaded += (_, _) => { if (on) return; on = true; users++; Changed += update; update(); if (DateTime.Now - last >= timer.Interval) Tick(); timer.Start(); };
        e.Unloaded += (_, _) => { if (!on) return; on = false; Changed -= update; if (--users == 0) timer.Stop(); };
    }
    public void Refresh() { last = default; if (users > 0) Tick(); else Changed?.Invoke(); }
    async void Tick()
    {
#if SELFTEST
        if (Frozen) { Changed?.Invoke(); return; }
#endif
        if (busy || Desk.Main == null || Desk.AllAsleep) return; busy = true;
        try { await Load(); Error = null; }
        catch (Oops e) { Error = e.Message; } catch (HttpRequestException) { Error = "Pas de connexion"; } catch (OperationCanceledException) { Error = "Le serveur ne répond pas"; } catch (Exception e) { Error = "Données illisibles (" + e.GetType().Name + ")"; }
        busy = false; last = DateTime.Now; Changed?.Invoke();
    }
    protected abstract Task Load();
}
public static class Feeds
{
    public static readonly WeatherFeed Weather = new(); public static readonly SystemFeed System = new(); public static readonly MediaFeed Media = new(); public static readonly GitFeed Git = new(); public static readonly AgendaFeed Agenda = new(); public static readonly NewsFeed News = new(); public static readonly SteamFeed Steam = new();
    public static readonly VolumeFeed Volume = new(); public static readonly EpicFeed Epic = new(); public static readonly DealsFeed Deals = new(); public static readonly PlayersFeed Players = new();
}

// ---------- Météo : Open-Meteo, gratuit et sans compte ----------
public class WeatherFeed : Feed
{
    public WeatherFeed() : base(1800) { }
    public record Day(DateTime Date, int Code, double Min, double Max); public double? Temp; public int Code; public bool Night; public double Wind; public List<Day> Days = new();
    static string N(double d) => d.ToString("0.###", CultureInfo.InvariantCulture);
    public static async Task<(string name, double lat, double lon)?> Find(string city)
    {
        using var j = JsonDocument.Parse(await Net.Get("https://geocoding-api.open-meteo.com/v1/search?count=1&language=fr&name=" + Uri.EscapeDataString(city)));
        if (!j.RootElement.TryGetProperty("results", out var r) || r.GetArrayLength() == 0) return null; var x = r[0];
        return (x.GetProperty("name").GetString() + (x.TryGetProperty("country_code", out var c) ? ", " + c.GetString() : ""), Math.Round(x.GetProperty("latitude").GetDouble(), 2), Math.Round(x.GetProperty("longitude").GetDouble(), 2));
    }
    protected override async Task Load()
    {
        if (string.IsNullOrEmpty(Links.City)) { Temp = null; Days.Clear(); throw new Oops("Choisis ta ville dans les réglages"); }
        using var j = JsonDocument.Parse(await Net.Get($"https://api.open-meteo.com/v1/forecast?latitude={N(Links.Lat)}&longitude={N(Links.Lon)}&current=temperature_2m,weather_code,is_day,wind_speed_10m&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=5"));
        var n = j.RootElement.GetProperty("current"); Temp = n.GetProperty("temperature_2m").GetDouble(); Code = n.GetProperty("weather_code").GetInt32(); Night = n.GetProperty("is_day").GetInt32() == 0; Wind = n.GetProperty("wind_speed_10m").GetDouble();
        var d = j.RootElement.GetProperty("daily"); Days = Enumerable.Range(0, d.GetProperty("time").GetArrayLength()).Select(i => new Day(DateTime.Parse(d.GetProperty("time")[i].GetString(), CultureInfo.InvariantCulture), d.GetProperty("weather_code")[i].GetInt32(), d.GetProperty("temperature_2m_min")[i].GetDouble(), d.GetProperty("temperature_2m_max")[i].GetDouble())).ToList();
    }
    public static (string icon, string text) Sky(int code, bool night = false) => code switch
    {
        0 => (night ? "🌙" : "☀", night ? "Nuit claire" : "Ensoleillé"), 1 or 2 => ("⛅", "Éclaircies"), 3 => ("☁", "Couvert"), 45 or 48 => ("🌫", "Brouillard"), >= 51 and <= 57 => ("🌦", "Bruine"), >= 61 and <= 67 => ("🌧", "Pluie"),
        >= 71 and <= 77 or 85 or 86 => ("❄", "Neige"), >= 80 and <= 82 => ("🌦", "Averses"), >= 95 => ("⛈", "Orage"), _ => ("☁", "Nuageux")
    };
}

// ---------- Processeur, mémoire, disque, réseau, batterie ----------
public class SystemFeed : Feed
{
    public SystemFeed() : base(2) { }
    public double Cpu, Ram, RamUsed, RamTotal, Disk, DiskFree, Down; public int? Battery; public bool Charging; long idle0, all0, net0, at0;
    protected override async Task Load()
    {
        Native.GetSystemTimes(out var idle, out var kernel, out var user); long all = kernel + user; if (all0 > 0 && all > all0) Cpu = 1 - (idle - idle0) / (double)(all - all0); idle0 = idle; all0 = all;
        var m = new Native.MEMORYSTATUS { len = 64 }; if (Native.GlobalMemoryStatusEx(ref m)) { RamTotal = m.total / 1073741824.0; RamUsed = RamTotal - m.avail / 1073741824.0; Ram = m.load / 100.0; }
        var p = WF.SystemInformation.PowerStatus; Battery = p.BatteryChargeStatus.HasFlag(WF.BatteryChargeStatus.NoSystemBattery) ? null : (int)Math.Round(p.BatteryLifePercent * 100); Charging = p.PowerLineStatus == WF.PowerLineStatus.Online;
        var (size, free, bytes) = await Task.Run(() =>
        {
            var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)); long b = 0; foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) if (n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211) try { b += n.GetIPStatistics().BytesReceived; } catch { }
            return (d.TotalSize, d.AvailableFreeSpace, b);
        });
        Disk = 1 - free / (double)size; DiskFree = free / 1073741824.0; long t = Environment.TickCount64; if (at0 > 0 && bytes >= net0 && t > at0) Down = (bytes - net0) * 1000.0 / (t - at0); net0 = bytes; at0 = t;
    }
}

// ---------- Musique en cours : Spotify, Deezer, navigateur… via Windows ----------
public class MediaFeed : Feed
{
    public MediaFeed() : base(2) { }
    GlobalSystemMediaTransportControlsSessionManager mgr; GlobalSystemMediaTransportControlsSession s; string key; public string Track, Artist, App; public bool Playing; public BitmapSource Art; public double Progress, Length; string id = "";
    protected override async Task Load()
    {
        mgr ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); var n = Cut ? null : mgr.GetCurrentSession(); GlobalSystemMediaTransportControlsSessionMediaProperties p = null; bool on = false;
        try { if (n != null) { p = await n.TryGetMediaPropertiesAsync(); on = n.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; } } catch (Exception) { p = null; }   // session fermée pendant la lecture
        // Entre deux morceaux, la session peut disparaître, perdre son titre ou laisser la place à une autre application en pause : on garde l'affichage un moment.
        if (p != null && !string.IsNullOrEmpty(p.Title) && (on || Track == null || n.SourceAppUserModelId == id)) gone = null;
        else if (Track != null) { gone ??= DateTime.Now; if (DateTime.Now - gone < Grace) { Soon(); return; } }
        if (p == null) { s = null; Track = null; Art = null; key = hash = artKey = null; Playing = false; return; }
        s = n; Artist = p.Artist; Playing = on;
        id = s.SourceAppUserModelId ?? ""; App = new[] { "Spotify", "Deezer", "Chrome", "Edge", "Firefox", "VLC", "YouTube" }.FirstOrDefault(a => id.Contains(a, StringComparison.OrdinalIgnoreCase)) ?? "Musique"; Track = string.IsNullOrEmpty(p.Title) ? App : p.Title;
        var t = s.GetTimelineProperties(); double len = Length = (t.EndTime - t.StartTime).TotalSeconds; Progress = len <= 0 ? 0 : Math.Clamp(((t.Position - t.StartTime).TotalSeconds + (Playing ? Math.Clamp((DateTimeOffset.Now - t.LastUpdatedTime).TotalSeconds, 0, len) : 0)) / len, 0, 1);
        // Le nouveau titre arrive souvent avec l'ancienne pochette, ou sans : on relit l'image plusieurs fois après un changement, puis de temps en temps.
        var now = DateTime.Now; var k = Track + "|" + Artist; if (k != key) { key = k; since = now; } else if (now - since > TimeSpan.FromSeconds(12) && now - read < TimeSpan.FromSeconds(20)) return;
        read = now; if (now - since < TimeSpan.FromSeconds(5)) Soon(); byte[] raw = null;
        try
        {
            if (Cover != null) raw = Cover();
            else if (p.Thumbnail != null) { using var r = await p.Thumbnail.OpenReadAsync(); if (r.Size is > 0 and <= 8 << 20) { using var src = r.AsStreamForRead(); var ms = new MemoryStream(); await src.CopyToAsync(ms); raw = ms.ToArray(); } }
            if (raw == null) { if (artKey != k && now - since >= Grace) { Art = null; hash = null; } return; }
            var h = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(raw)); artKey = k; if (h == hash && Art != null) return;
            Art = await Task.Run(() => { var b = new BitmapImage(); b.BeginInit(); b.StreamSource = new MemoryStream(raw); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelHeight = 180; b.EndInit(); b.Freeze(); return (BitmapSource)b; }); hash = h;
        }
        catch (Exception e) when (e is not Oops) { }   // image illisible pour l'instant : nouvel essai au passage suivant
    }
    static readonly TimeSpan Grace = TimeSpan.FromSeconds(6); DateTime? gone; string hash, artKey; DateTime since, read; bool soon; public bool Cut; public Func<byte[]> Cover;   // Cut et Cover : coupure et pochette simulées par les tests
    async void Soon() { if (soon) return; soon = true; await Task.Delay(400); soon = false; Refresh(); }
    public async void Do(string a)
    {
        try { if (s == null) return; if (a == "play") await s.TryTogglePlayPauseAsync(); else if (a == "next") await s.TrySkipNextAsync(); else if (!await s.TrySkipPreviousAsync()) await s.TryChangePlaybackPositionAsync(0); await Task.Delay(350); } catch { }
        Refresh();
    }
    public async void Seek(double at)
    {
        try { if (s == null) return; var t = s.GetTimelineProperties(); await s.TryChangePlaybackPositionAsync((long)(t.StartTime.Ticks + (t.EndTime - t.StartTime).Ticks * Math.Clamp(at, 0, 1))); await Task.Delay(350); } catch { }
        Refresh();
    }
    /// Ramène l'application qui joue : sa fenêtre si elle existe, sinon (réduite près de l'horloge) en la relançant, ce qui la fait réapparaître.
    public async void Open()
    {
        if (id == "") return; string app = App, key = Path.GetFileNameWithoutExtension(id), aumid = id;
        var (win, exe) = await Task.Run(() =>
        {
            IntPtr w = IntPtr.Zero; string path = null;
            foreach (var p in System.Diagnostics.Process.GetProcesses()) using (p)
                try { if (!p.ProcessName.Equals(key, StringComparison.OrdinalIgnoreCase) && !p.ProcessName.Equals(app == "Edge" ? "msedge" : app, StringComparison.OrdinalIgnoreCase)) continue; if (w == IntPtr.Zero) w = p.MainWindowHandle; path ??= p.MainModule?.FileName; } catch { }
            return (w, path);
        });
        if (win != IntPtr.Zero) { if (Native.IsIconic(win)) Native.ShowWindow(win, 9); Native.SetForegroundWindow(win); return; }
        try
        {
            if (exe != null) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) })?.Dispose();
            else if (Regex.IsMatch(aumid, @"^[\w.!\-]+$")) System.Diagnostics.Process.Start(Desk.Explorer, @"shell:AppsFolder\" + aumid)?.Dispose();
        }
        catch { }
    }
}

// ---------- GitHub ----------
public class GitFeed : Feed
{
    public GitFeed() : base(300) { }
    public record Pull(string Title, string Repo, int Number, string Url, bool Draft, string Checks, string Review); public List<Pull> Mine = new(), Reviews = new(); public string Login;
    public static bool Ready => Secrets.Has("github") || !string.IsNullOrEmpty(Links.GitHubUser); public static bool ValidUser(string s) => Regex.IsMatch(s ?? "", @"^[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})$");
    const string Query = "query($a:String!,$b:String!){viewer{login} a:search(type:ISSUE,query:$a,first:15){nodes{...P}} b:search(type:ISSUE,query:$b,first:15){nodes{...P}}} fragment P on PullRequest{title url number isDraft reviewDecision repository{nameWithOwner} commits(last:1){nodes{commit{statusCheckRollup{state}}}}}";
    protected override async Task Load()
    {
        var token = Secrets.Get("github"); if (token != null)
        {
            using var j = await Net.GitHub("graphql", new { query = Query, variables = new { a = "is:pr is:open archived:false author:@me sort:updated-desc", b = "is:pr is:open archived:false review-requested:@me sort:updated-desc" } }, token);
            if (!j.RootElement.TryGetProperty("data", out var d) || d.ValueKind != JsonValueKind.Object) throw new Oops("GitHub a refusé la demande : vérifie les droits du jeton");
            Login = d.GetProperty("viewer").GetProperty("login").GetString(); Mine = Parse(d.GetProperty("a")); Reviews = Parse(d.GetProperty("b")); return;
        }
        var u = Links.GitHubUser; if (!ValidUser(u)) { Mine = new(); Reviews = new(); throw new Oops("Connecte GitHub dans les réglages"); } Login = u; Mine = await Public("author:" + u); Reviews = await Public("review-requested:" + u);
    }
    static async Task<List<Pull>> Public(string who)
    {
        using var j = await Net.GitHub("search/issues?per_page=15&sort=updated&q=" + Uri.EscapeDataString("is:pr is:open archived:false " + who), null, null);
        return j.RootElement.GetProperty("items").EnumerateArray().Select(x => new Pull(x.GetProperty("title").GetString(), string.Join("/", x.GetProperty("repository_url").GetString().Split('/')[^2..]), x.GetProperty("number").GetInt32(), x.GetProperty("html_url").GetString(), x.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True, null, null)).ToList();
    }
    static List<Pull> Parse(JsonElement s) => s.GetProperty("nodes").EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object && x.TryGetProperty("url", out _)).Select(x =>
    {
        string ck = null; if (x.GetProperty("commits") is { ValueKind: JsonValueKind.Object } cs && cs.GetProperty("nodes") is { ValueKind: JsonValueKind.Array } c && c.GetArrayLength() > 0 && c[0].ValueKind == JsonValueKind.Object && c[0].GetProperty("commit").GetProperty("statusCheckRollup") is { ValueKind: JsonValueKind.Object } r) ck = r.GetProperty("state").GetString();
        return new Pull(x.GetProperty("title").GetString(), x.GetProperty("repository").GetProperty("nameWithOwner").GetString(), x.GetProperty("number").GetInt32(), x.GetProperty("url").GetString(), x.GetProperty("isDraft").GetBoolean(), ck, x.GetProperty("reviewDecision").GetString());
    }).ToList();
}

// ---------- Agenda : n'importe quel lien iCal (Google Agenda, Outlook, iCloud) ----------
public class AgendaFeed : Feed
{
    public AgendaFeed() : base(900) { }
    public record Event(DateTime Start, bool AllDay, string Title); public List<Event> Next = new();
    protected override async Task Load()
    {
        var u = Secrets.Get("ical"); if (u == null) { Next = new(); return; }
        var text = Encoding.UTF8.GetString(await Net.Get(u)); Next = await Task.Run(() => Parse(text, DateTime.Today, DateTime.Today.AddDays(60)));
    }
    public static List<Event> Parse(string ics, DateTime from, DateTime to)
    {
        var res = new List<Event>(); Dictionary<string, (string arg, string val)> e = null; var skip = new HashSet<DateTime>();
        foreach (var l in Regex.Replace(ics, "\r?\n[ \t]", "").Split('\n'))
        {
            var line = l.TrimEnd('\r'); if (line == "BEGIN:VEVENT") { e = new(); skip.Clear(); continue; } if (e == null) continue;
            if (line == "END:VEVENT") { Add(e); e = null; if (res.Count > 3000) break; continue; }
            int c = line.IndexOf(':'); if (c < 0) continue; var k = line[..c]; int sc = k.IndexOf(';'); var name = sc < 0 ? k : k[..sc]; if (name == "EXDATE") { foreach (var x in line[(c + 1)..].Split(',')) if (When(k, x) is var (d, _)) skip.Add(d); } else e.TryAdd(name, (k, line[(c + 1)..]));
        }
        return res.OrderBy(x => x.Start).ToList();
        void Add(Dictionary<string, (string arg, string val)> v)
        {
            if (!v.TryGetValue("DTSTART", out var s) || When(s.arg, s.val) is not var (start, day) || v.TryGetValue("STATUS", out var st) && st.val == "CANCELLED") return;
            var title = v.TryGetValue("SUMMARY", out var t) ? Regex.Replace(t.val, @"\\(.)", m => m.Groups[1].Value is "n" or "N" ? " " : m.Groups[1].Value) : "(sans titre)"; void Put(DateTime d) { if (d >= from && d < to && !skip.Contains(d)) res.Add(new(d, day, title)); }
            if (!v.TryGetValue("RRULE", out var rr)) { Put(start); return; }
            var r = rr.val.Split(';').Select(x => x.Split('=')).Where(x => x.Length == 2).GroupBy(x => x[0]).ToDictionary(x => x.Key, x => x.First()[1]); int step = r.TryGetValue("INTERVAL", out var iv) && int.TryParse(iv, out var n) ? Math.Clamp(n, 1, 1000) : 1, left = r.TryGetValue("COUNT", out var cs) && int.TryParse(cs, out var cn) ? cn : int.MaxValue;
            var until = r.TryGetValue("UNTIL", out var us) && When("UNTIL", us) is var (ud, uday) ? uday ? ud.AddDays(1) : ud : DateTime.MaxValue; var freq = r.GetValueOrDefault("FREQ");
            var days = freq == "WEEKLY" && r.TryGetValue("BYDAY", out var by) ? by.Split(',').Select(x => Array.IndexOf(new[] { "SU", "MO", "TU", "WE", "TH", "FR", "SA" }, x[^Math.Min(2, x.Length)..])).Where(x => x >= 0).Select(x => (x + 6) % 7).OrderBy(x => x).ToList() : null; var monday = start.AddDays(-(((int)start.DayOfWeek + 6) % 7));
            for (int k = 0; k < 20000 && left > 0; k++)
            {
                if (days is { Count: > 0 }) { var w = monday.AddDays(7L * k * step); if (w >= to || w > until) return; foreach (var x in days) { var d = w.AddDays(x); if (d < start || d > until || left-- <= 0) continue; Put(d); } continue; }
                DateTime o; try { o = freq switch { "DAILY" => start.AddDays((double)k * step), "WEEKLY" => start.AddDays(7.0 * k * step), "MONTHLY" => start.AddMonths(k * step), "YEARLY" => start.AddYears(k * step), _ => DateTime.MaxValue }; } catch (ArgumentOutOfRangeException) { return; }
                if (o >= to || o > until) return; if (o.Day != start.Day && freq is "MONTHLY" or "YEARLY" && o.Day != start.Day) continue; left--; Put(o);
            }
        }
    }
    /// Date du fichier : UTC convertie en heure locale ; les autres fuseaux sont lus comme heure locale.
    static (DateTime, bool)? When(string arg, string v)
    {
        v = v.Trim(); if (DateTime.TryParseExact(v, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return (d, true);
        if (v.EndsWith('Z') && DateTime.TryParseExact(v, "yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out d)) return (d, false);
        if (!DateTime.TryParseExact(v, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return null;
        var m = Regex.Match(arg, "TZID=\"?([^;:\"]+)"); if (m.Success) try { d = TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(d, DateTimeKind.Unspecified), TimeZoneInfo.FindSystemTimeZoneById(m.Groups[1].Value), TimeZoneInfo.Local); } catch { }
        return (d, false);
    }
}

// ---------- Actualités : RSS ou Atom ----------
public class NewsFeed : Feed
{
    public NewsFeed() : base(1200) { }
    public record Entry(string Title, string Url, DateTime? At); public List<Entry> Items = new(); public string Source;
    protected override async Task Load()
    {
        var u = Links.FeedUrl; if (string.IsNullOrEmpty(u)) { Items = new(); Source = null; throw new Oops("Ajoute un flux RSS dans les réglages"); }
        var b = await Net.Get(u); (Source, Items) = await Task.Run(() => Parse(b));
    }
    /// XML venu d'Internet : ni DTD, ni ressource externe.
    public static (string, List<Entry>) Parse(byte[] xml)
    {
        var d = new XmlDocument { XmlResolver = null }; using (var r = XmlReader.Create(new MemoryStream(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 8 << 20 })) d.Load(r);
        string T(XmlNode n, string name) => n?.ChildNodes.Cast<XmlNode>().FirstOrDefault(x => x.LocalName == name)?.InnerText.Trim();
        var list = d.SelectNodes("//*[local-name()='item' or local-name()='entry']").Cast<XmlNode>().Take(20).Select(n =>
        {
            var link = T(n, "link"); if (string.IsNullOrEmpty(link)) link = n.ChildNodes.Cast<XmlNode>().Where(x => x.LocalName == "link").Select(x => x.Attributes?["href"]?.Value).FirstOrDefault(x => x != null);
            return new Entry(Regex.Replace(System.Net.WebUtility.HtmlDecode(T(n, "title") ?? ""), "<[^>]*>|\\s+", " ").Trim(), link, DateTimeOffset.TryParse(T(n, "pubDate") ?? T(n, "updated") ?? T(n, "published"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at.LocalDateTime : null);
        }).Where(x => x.Title != "").ToList();
        return (T(d.SelectSingleNode("//*[local-name()='channel' or local-name()='feed']"), "title"), list);
    }
}

// ---------- Steam : temps de jeu, lu sur le disque ----------
public class SteamFeed : Feed
{
    public SteamFeed() : base(120) { }
    protected override Task Load() => Task.Run(Steam.Read);
}
public static class Steam
{
    public record Game(int Id, string Name, DateTime Last, int Minutes); public static volatile List<Game> Recent = new(); static volatile Dictionary<int, Game> by = new(); static DateTime read;
    static string Root => (Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", "") as string ?? "").Replace('/', '\\');
    public static void Read()
    {
        if (DateTime.Now - read < TimeSpan.FromSeconds(60)) return; read = DateTime.Now; var root = Root; if (root == "" || !Directory.Exists(root)) return;
        var names = new Dictionary<int, string>(); var libs = new List<string> { root }; var lf = Path.Combine(root, "steamapps", "libraryfolders.vdf"); if (File.Exists(lf)) libs.AddRange(Regex.Matches(File.ReadAllText(lf), "\"path\"\\s+\"([^\"]+)\"").Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));
        foreach (var l in libs.Select(x => Path.Combine(x, "steamapps")).Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists)) foreach (var f in Directory.GetFiles(l, "appmanifest_*.acf")) { var t = File.ReadAllText(f); var i = Regex.Match(t, "\"appid\"\\s+\"(\\d+)\""); var n = Regex.Match(t, "\"name\"\\s+\"([^\"]+)\""); if (i.Success && n.Success && int.TryParse(i.Groups[1].Value, out var id)) names[id] = n.Groups[1].Value; }
        var all = new Dictionary<int, Game>(); var ud = Path.Combine(root, "userdata");
        if (Directory.Exists(ud)) foreach (var f in Directory.GetDirectories(ud).Select(d => Path.Combine(d, "config", "localconfig.vdf")).Where(File.Exists))
            Parse(File.ReadAllText(f), names, all);
        by = all; Recent = all.Values.Where(g => g.Name != null && g.Id != 228980).OrderByDescending(g => g.Last).Take(6).ToList();
    }
    /// Fichier de Steam : blocs imbriqués "clé" { ... } et paires "clé" "valeur".
    static void Parse(string text, Dictionary<int, string> names, Dictionary<int, Game> all)
    {
        var path = new Stack<string>(); string key = null; long at = 0; int min = 0;
        foreach (Match m in Regex.Matches(text, "\"((?:[^\"\\\\]|\\\\.)*)\"|[{}]", RegexOptions.None, TimeSpan.FromSeconds(5)))
        {
            if (m.Value == "{") { path.Push(key ?? ""); key = null; if (IsApp()) { at = 0; min = 0; } }
            else if (m.Value == "}") { if (path.Count == 0) return; if (IsApp() && at > 0 && int.TryParse(path.Peek(), out var id)) all[id] = new(id, names.GetValueOrDefault(id), DateTimeOffset.FromUnixTimeSeconds(at).LocalDateTime, min); path.Pop(); key = null; }
            else if (key == null) key = m.Groups[1].Value;
            else { if (IsApp()) { if (key == "LastPlayed" && long.TryParse(m.Groups[1].Value, out var t) && t is > 0 and < 9999999999) at = t; else if (key == "Playtime" && int.TryParse(m.Groups[1].Value, out var p)) min = p; } key = null; }
        }
        bool IsApp() => path.Count > 1 && path.ElementAt(1).Equals("apps", StringComparison.OrdinalIgnoreCase);
    }
    public static string Ago(DateTime d) { int n = (DateTime.Today - d.Date).Days; return n <= 0 ? "aujourd'hui" : n == 1 ? "hier" : n < 31 ? $"il y a {n} jours" : n < 365 ? $"il y a {n / 30} mois" : $"il y a {n / 365} an{(n >= 730 ? "s" : "")}"; }
    public static string Hours(int m) => m < 60 ? m + " min" : m / 60 + " h";
    public static string Info(Item i)
    {
        if (read == default) Task.Run(() => { try { Read(); } catch { } });
        var id = GameArt.IdOf(i); return id != null && by.TryGetValue(id.Value, out var g) ? $"{(g.Minutes > 0 ? Hours(g.Minutes) + " de jeu   ·   " : "")}dernière partie {Ago(g.Last)}" : null;
    }
}
/// Réglages des connexions : gardés avec les secrets pour qu'un bureau sauvegardé ou « Annuler » ne les change pas.
public static class Links
{
    static double D(string k) => double.TryParse(Secrets.Get(k), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    public static string City => Secrets.Get("city"); public static double Lat => D("lat"); public static double Lon => D("lon"); public static string GitHubUser => Secrets.Get("github-user"); public static string FeedUrl => Secrets.Get("rss");
    public static void Place(string name, double lat, double lon) { Secrets.Set("lat", lat.ToString(CultureInfo.InvariantCulture)); Secrets.Set("lon", lon.ToString(CultureInfo.InvariantCulture)); Secrets.Set("city", name); }
}
