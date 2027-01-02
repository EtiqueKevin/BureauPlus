using System.Diagnostics;
using System.Threading;
namespace BureauPlus;

public class App : Application
{
    public static bool Quitting;
    static WF.NotifyIcon tray; static HwndSource host; static EventWaitHandle show; static Mutex mutex; static SettingsWindow settings;

    [STAThread]
    public static void Main(string[] args)
    {
        // Un nom d'instance par dossier de données.
        var id = "BureauPlus-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Store.Dir.ToLowerInvariant())))[..12];
        mutex = new Mutex(false, id); bool mine;
        try { mine = mutex.WaitOne(args.Contains("--relance") ? 8000 : 0); } catch (AbandonedMutexException) { mine = true; }
        show = new EventWaitHandle(false, EventResetMode.AutoReset, id + "-show");
        if (!mine) { show.Set(); return; }
        AppContext.SetSwitch("Switch.System.Windows.Appearance.DisableFluentThemeWindowBackdrop", true);
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown, ThemeMode = ThemeMode.Dark };
        app.DispatcherUnhandledException += (_, e) =>
        {
            try { File.AppendAllText(Path.Combine(Store.Dir, "erreurs.log"), $"{DateTime.Now:s} {e.Exception}\n\n"); } catch { }
            e.Handled = true;
        };
        app.Startup += (_, _) => app.Begin(args);
        app.SessionEnding += (_, _) => { Quitting = true; Store.SaveNow(); };
        app.Run();
    }

    void Begin(string[] args)
    {
        Timing.Mark("WPF prêt");
        if (args.Contains("--activer-demarrage")) { Directory.CreateDirectory(Store.Dir); var er = AutoStart.Set(true); if (er != null) File.WriteAllText(Path.Combine(Store.Dir, "erreurs.log"), er); Shutdown(er == null ? 0 : 1); return; }
        foreach (var o in Directory.GetFiles(AppContext.BaseDirectory, "BureauPlus*.old")) try { File.Delete(o); } catch { }   // restes d'une mise à jour faite appli ouverte
        Store.Load(); bool first = Store.FirstRun;
        var d = new Desk(); d.Show(); Timing.Mark("fenêtre créée");
        // Fenêtre cachée : raccourci global + redémarrage de l'Explorateur Windows.
        host = new HwndSource(new HwndSourceParameters("BureauPlusHost") { Width = 0, Height = 0, WindowStyle = 0 });
        Native.RegisterHotKey(host.Handle, 1, 0x4003, 0x42); // Ctrl+Alt+B
        int created = Native.RegisterWindowMessage("TaskbarCreated");
        host.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool hd) => { if (m == 0x312) Toggle(); else if (m == created && !Desk.AttachAll()) Relaunch(); return IntPtr.Zero; });

        tray = new WF.NotifyIcon { Text = "BureauPlus", Icon = TrayIcon(), Visible = true, ContextMenuStrip = new WF.ContextMenuStrip() };
        var it = tray.ContextMenuStrip.Items;
        it.Add("Personnaliser…", null, (_, _) => OpenSettings(0));
        it.Add("Afficher / masquer (Ctrl+Alt+B)", null, (_, _) => Toggle());
        it.Add("Annuler la dernière action", null, (_, _) => Desk.Main.Undo());
        it.Add("-"); it.Add("Quitter", null, (_, _) => Quit());
        tray.DoubleClick += (_, _) => OpenSettings(0);
        new Thread(() => { while (true) { show.WaitOne(); Dispatcher.BeginInvoke(() => OpenSettings(0)); } }) { IsBackground = true }.Start();
#if SELFTEST
        var tf = Path.Combine(Store.Dir, "selftest.txt"); if (Environment.GetEnvironmentVariable("TEST") == "perf") d.RunPerf(tf); else if (Desk.Demo) d.RunDemo(tf); else if (Environment.GetEnvironmentVariable("TEST") == "hdr") d.RunHdr(tf); else if (Environment.GetEnvironmentVariable("TEST") == "layouts") d.RunLayoutsTest(tf); else if (Environment.GetEnvironmentVariable("TEST") == "sections") d.RunSectionsTest(tf); else d.RunSelfTest(tf); return;
#else
        if (first || args.Contains("--reglages")) OpenSettings(0);
        if (first) Store.Cfg.Version = 2; else d.Upgrade();
#endif
    }

    static System.Drawing.Icon TrayIcon() =>
        System.Drawing.Icon.ExtractIcon(Environment.ProcessPath, 0, WF.SystemInformation.SmallIconSize.Width) ?? System.Drawing.SystemIcons.Application;
    static void Toggle() { Desk.ToggleAll(); }
    public static void OpenSettings(int page)
    {
        if (settings == null) { settings = new SettingsWindow(); settings.Closed += (_, _) => settings = null; settings.Show(); }
        settings.Go(page); if (settings.WindowState == WindowState.Minimized) settings.WindowState = WindowState.Normal; settings.Activate();
    }
    public static void Notify(string title, string text) { System.Media.SystemSounds.Exclamation.Play(); tray?.ShowBalloonTip(8000, title, text, WF.ToolTipIcon.Info); }
    public static void SettingsRefresh() => settings?.Reload();
    static void Relaunch() { Store.SaveNow(); Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--relance") { UseShellExecute = false }); End(); }
    /// Réglages ouverts : ne pas relancer sous les yeux de la personne.
    public static bool Busy => settings != null;
    public static void Recover()
    {
#if SELFTEST
        Recovered++; if (Environment.GetEnvironmentVariable("RELANCE") != "1") return;
#endif
        Relaunch();
    }
#if SELFTEST
    public static int Recovered;
#endif
    public static void Quit() { Store.SaveNow(); End(); }
    static void End() { Quitting = true; if (tray != null) tray.Visible = false; Current.Shutdown(); }

}
