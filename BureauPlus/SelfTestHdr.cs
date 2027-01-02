#if SELFTEST
using System.Runtime.InteropServices;
using System.Threading.Tasks;
namespace BureauPlus;

/// TEST=hdr : bascule le HDR de l'écran principal pendant que l'application tourne, mesure la fluidité, puis le remet comme il était.
public partial class Desk
{
    [DllImport("user32")] static extern int GetDisplayConfigBufferSizes(uint f, out uint p, out uint m);
    [DllImport("user32")] static extern int QueryDisplayConfig(uint f, ref uint p, byte[] pa, ref uint m, byte[] ma, IntPtr t);
    [DllImport("user32")] static extern int DisplayConfigGetDeviceInfo(byte[] b);
    [DllImport("user32")] static extern int DisplayConfigSetDeviceInfo(byte[] b);
    /// Entête d'une demande : type, taille, carte, cible.
    static byte[] Ask(int type, int size, byte[] path, int at) { var b = new byte[size]; BitConverter.GetBytes(type).CopyTo(b, 0); BitConverter.GetBytes(size).CopyTo(b, 4); Array.Copy(path, at, b, 8, 12); return b; }
    static (byte[] path, bool on)? MainHdr()
    {
        GetDisplayConfigBufferSizes(2, out var p, out var m); var pa = new byte[p * 72]; if (QueryDisplayConfig(2, ref p, pa, ref m, new byte[m * 64], IntPtr.Zero) != 0) return null;
        for (int i = 0; i < p; i++)
        {
            var s = Ask(1, 84, pa, i * 72); DisplayConfigGetDeviceInfo(s); if (System.Text.Encoding.Unicode.GetString(s, 20, 64).TrimEnd('\0') != WF.Screen.PrimaryScreen.DeviceName) continue;
            var path = pa[(i * 72)..(i * 72 + 72)]; var b = Ask(9, 32, path, 20); if (DisplayConfigGetDeviceInfo(b) != 0) return null; return (path, (b[20] & 2) != 0);
        }
        return null;
    }
    static int SetHdr(byte[] path, bool on) { if (Environment.GetEnvironmentVariable("SIM") == "1") { foreach (var d in All) d.ScreenChanged(null, null); return 0; } var b = Ask(10, 24, path, 20); b[20] = (byte)(on ? 1 : 0); return DisplayConfigSetDeviceInfo(b); }

    // ---------- Où passe le temps : adresse courante de chaque fil actif, rapportée à sa bibliothèque ----------
    [DllImport("kernel32")] static extern IntPtr OpenThread(uint a, bool i, int id); [DllImport("kernel32")] static extern uint SuspendThread(IntPtr h); [DllImport("kernel32")] static extern uint ResumeThread(IntPtr h); [DllImport("kernel32")] static extern bool GetThreadContext(IntPtr h, IntPtr c); [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32")] static extern int GetCurrentThreadId();
    static string Where(int ms)
    {
        var raw = Marshal.AllocHGlobal(1300); var c = (IntPtr)(((long)raw + 15) & ~15L); int self = GetCurrentThreadId(); var me = System.Diagnostics.Process.GetCurrentProcess(); var ts = new List<(int id, IntPtr h, double cpu)>();
        foreach (System.Diagnostics.ProcessThread t in me.Threads) if (t.Id != self) try { ts.Add((t.Id, OpenThread(0x4A, false, t.Id), t.TotalProcessorTime.TotalMilliseconds)); } catch { }
        var hits = new List<(int id, long ip)>(200000); var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms) { foreach (var t in ts) { if (t.h == IntPtr.Zero) continue; Marshal.WriteInt32(c, 0x30, 0x100001); if (SuspendThread(t.h) == uint.MaxValue) continue; long ip = GetThreadContext(t.h, c) ? Marshal.ReadInt64(c, 0xF8) : 0; ResumeThread(t.h); hits.Add((t.id, ip)); } System.Threading.Thread.Sleep(2); }
        foreach (var t in ts) CloseHandle(t.h); Marshal.FreeHGlobal(raw); me.Refresh(); var mods = me.Modules.Cast<System.Diagnostics.ProcessModule>().Select(m => (a: (long)m.BaseAddress, e: (long)m.BaseAddress + m.ModuleMemorySize, n: m.ModuleName)).ToList(); string Mod(long ip) => mods.FirstOrDefault(m => ip >= m.a && ip < m.e).n ?? "jit";
        var now = new Dictionary<int, double>(); foreach (System.Diagnostics.ProcessThread t in me.Threads) try { now[t.Id] = t.TotalProcessorTime.TotalMilliseconds; } catch { }
        return string.Join("\n", ts.Select(t => (t.id, used: now.GetValueOrDefault(t.id, t.cpu) - t.cpu)).Where(t => t.used > ms * .08).OrderByDescending(t => t.used).Take(5).Select(t => { var l = hits.Where(x => x.id == t.id).ToList(); return $"        fil {t.id} {t.used / ms:P0} : " + string.Join(", ", l.GroupBy(x => Mod(x.ip)).OrderByDescending(g => g.Count()).Take(6).Select(g => $"{g.Key} {100 * g.Count() / l.Count}%")); }));
    }
    public async void RunHdr(string file)
    {
        var log = new List<string>(); void L(string s) { log.Add(s); File.WriteAllLines(file, log); } var start = MainHdr();
        if (Environment.GetCommandLineArgs().Contains("--relance")) { await Wait(1500); File.AppendAllText(file, $"{(IsVisible ? "OK" : "ECHEC")}    relancée pour de vrai\n"); App.Quit(); return; }
        try
        {
            if (Environment.GetEnvironmentVariable("GARDE") == "1")
            {
                // Aucun basculement ici : le signal « écran changé » est imité, et la lenteur est provoquée.
                await Wait(5000); ScreenChanged(null, null); await Wait(7500); L($"{(App.Recovered == 0 ? "OK" : "ECHEC")}    fluide : pas de relance"); L($"       {await Rate():n0} images/s");
                EventHandler heavy = (_, _) => System.Threading.Thread.Sleep(110); CompositionTarget.Rendering += heavy; L($"       {await Rate():n0} images/s une fois ralentie"); ScreenChanged(null, null); await Wait(4500); CompositionTarget.Rendering -= heavy; await Wait(4500); L($"{(App.Recovered == 0 ? "OK" : "ECHEC")}    lenteur passagère : pas de relance");
                CompositionTarget.Rendering += heavy; ScreenChanged(null, null); await Wait(12000); CompositionTarget.Rendering -= heavy; L($"{(App.Recovered == 1 ? "OK" : "ECHEC")}    lenteur durable : une relance"); App.Quit(); return;
            }
            if (start == null) { L("ECHEC état HDR illisible"); App.Quit(); return; }
            var clock = System.Diagnostics.Stopwatch.StartNew(); int disp = 0, pref = 0; Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => disp++; Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, _) => pref++; RenderCapability.TierChanged += (_, _) => L($"   {clock.Elapsed.TotalSeconds:n1}s niveau de rendu -> {RenderCapability.Tier >> 16}");
            async Task M(string name, Panel on = null, int span = 1500)
            {
                on ??= root; var full = new Rectangle { Fill = new SolidColorBrush(Color.FromArgb(3, 0, 0, 0)), IsHitTestVisible = false }; on.Children.Add(full); var t = new List<double>(); TimeSpan last = default; var me = System.Diagnostics.Process.GetCurrentProcess(); var cpu = me.TotalProcessorTime; var sw = System.Diagnostics.Stopwatch.StartNew();
                EventHandler h = (_, e) => { var r = ((RenderingEventArgs)e).RenderingTime; if (r != last) { last = r; t.Add(sw.Elapsed.TotalMilliseconds); } };
                full.BeginAnimation(OpacityProperty, new DoubleAnimation(1, .2, TimeSpan.FromMilliseconds(300)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever }); CompositionTarget.Rendering += h; var where = Task.Run(() => Where(span - 50)); await Task.Delay(span); CompositionTarget.Rendering -= h; double ms = sw.Elapsed.TotalMilliseconds; on.Children.Remove(full); me.Refresh();
                L($"{clock.Elapsed.TotalSeconds,5:n1}s {name}: {t.Count / ms * 1000:n0} i/s, pire {(t.Count > 1 ? t.Zip(t.Skip(1), (a, b) => b - a).Max() : ms):n0} ms, processeur {(me.TotalProcessorTime - cpu).TotalMilliseconds / ms:P0}, rendu {RenderCapability.Tier >> 16}, écran {disp}, préf {pref}, bureaux {All.Count}, fenêtre {ActualWidth:n0}x{ActualHeight:n0}"); L(await where);
            }
            await Wait(6500); await M($"départ, HDR {(start.Value.on ? "actif" : "éteint")}");
            foreach (var on in new[] { !start.Value.on, start.Value.on })
            {
                L($"--- HDR {(on ? "actif" : "éteint")}, retour {SetHdr(MainHdr().Value.path, on)}"); for (int k = 0; k < 6; k++) await M("suite " + k, null, 1000);
            }
        }
        catch (Exception e) { L("ECHEC " + e); }
        finally { if (start != null && MainHdr() is { } now && now.on != start.Value.on) { SetHdr(now.path, start.Value.on); await Wait(1500); } L($"HDR remis : {(MainHdr()?.on == start?.on ? "OK" : "ECHEC")}"); }
        App.Quit();
    }
}
#endif
