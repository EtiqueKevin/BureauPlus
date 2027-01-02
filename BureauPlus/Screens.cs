namespace BureauPlus;

/// Un bureau par écran. Le principal gère les fichiers ; les autres montrent le même contenu, chacun avec sa taille, son groupe ouvert et son panneau.
public partial class Desk
{
    public static readonly string[] ScreenModes = { "Écran principal", "Tous les écrans", "Fond seul sur les autres" };
    /// Le bureau en cours d'utilisation (sous la souris, ou en train de se dessiner) ; c'est à lui que se rapportent Organizer.Area et le fond flouté.
    public static Desk I { get; private set; }
    public static Desk Main { get; private set; }
    public static readonly List<Desk> All = new();
    public Size Area = new(1200, 700), Glass; public BitmapSource GlassBmp;

    readonly string device;                 // null = écran principal
    bool extra => device != null; bool bare => extra && Cfg.Screens == ScreenModes[2];
    bool gone, wide; bool? free; double zoom = 1; static bool ready; static System.Drawing.Rectangle[] bounds = Array.Empty<System.Drawing.Rectangle>();
    public Desk() : this(null) { }

    WF.Screen Screen => device == null ? WF.Screen.PrimaryScreen : WF.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == device && !s.Primary);
    static bool Free => !(Board.On && Board.Groups.Count > 0);

    void Follow()
    {
        void Me() { if (!gone) I = this; }
        MouseEnter += (_, _) => Me(); PreviewMouseDown += (_, _) => Me(); PreviewKeyDown += (_, _) => Me(); PreviewDragEnter += (_, _) => Me(); Activated += (_, _) => Me();
    }
    /// Exécute une action pour ce bureau sans changer celui que la personne utilise.
    void With(Action a) { var was = I; I = this; try { a(); } finally { I = was is { gone: false } ? was : Main; } }

    /// Un changement vient d'être fait ici : les autres écrans se redessinent juste après.
    void Others() { foreach (var d in All) if (d != this) d.Soon(); }
    public static void Changed() => I?.Others();
    void Soon() { refresh.Stop(); refresh.Start(); }
    public void RefreshSoon() { wide = true; Soon(); }
    void RefreshDue() { refresh.Stop(); if (gone) return; bool w = wide; wide = false; if (w) Refresh(); else With(Redraw); }
    void Redraw() { if (extra) FitScreen(); Wallpaper(); Rebuild(); }
    public void Refresh() { Main.With(Organizer.Regrid); With(Redraw); Store.SaveLater(); Others(); if (ready) Dispatcher.BeginInvoke(UpdateScreens); }

    /// Ouvre ou ferme les bureaux des autres écrans selon le réglage et les écrans branchés.
    public static void UpdateScreens()
    {
        if (App.Quitting) return; ready = true; var all = WF.Screen.AllScreens; bounds = all.Select(s => s.Bounds).ToArray();
        var want = Cfg.Screens == ScreenModes[1] || Cfg.Screens == ScreenModes[2] ? all.Where(s => !s.Primary).Select(s => s.DeviceName).ToList() : new();
        foreach (var d in All.Where(d => d.extra && !want.Contains(d.device)).ToList()) d.Remove();
        foreach (var n in want) if (!All.Any(d => d.device == n)) { var was = I; try { new Desk(n).Show(); } finally { I = was; } if (!Main.IsVisible) All[^1].Hide(); }
    }
    void Remove()
    {
        gone = true; All.Remove(this); if (I == this) I = Main; if (drag != null || pressed) Release();
        second.Stop(); refresh.Stop(); StopVideo(); if (board != null) board.Dead = true; board = null; panel = null; layer.Children.Clear(); air.Children.Clear(); wall.Children.Clear(); Hide();
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => { Close(); Main.board?.Settle(); });   // laisse d'abord les widgets se détacher des flux, sinon ils resteraient en mémoire
    }
    public static void ToggleAll() { bool on = Main.IsVisible; foreach (var d in All.ToList()) if (on) d.Hide(); else d.Show(); }
    /// Renvoie faux si le bureau principal était déjà rattaché à l'Explorateur.
    public static bool AttachAll() { bool ok = Main.Attach(); foreach (var d in All) if (d != Main) d.Attach(); return ok; }

    // ---------- Fluidité après un changement d'écran ----------
    static int guard;
    /// Basculer le HDR peut laisser WPF recréer l'accès aux cartes graphiques à chaque image, sans fin (environ 10 images/s). Si c'est le cas, seule une relance en sort à coup sûr.
    async void Guard()
    {
        int id = ++guard, slow = 0; await System.Threading.Tasks.Task.Delay(2500);
        while (id == guard && !App.Quitting)
        {
            if (Asleep || Game() || drag != null || App.Busy) { slow = 0; await System.Threading.Tasks.Task.Delay(3000); continue; }   // rien à voir, ou mauvais moment : on attend
            if (await Rate() >= 25) return;
            if (++slow == 3) { App.Recover(); return; }
            await System.Threading.Tasks.Task.Delay(500);
        }
    }
    /// Images par seconde réellement produites, mesurées sur un point invisible.
    async System.Threading.Tasks.Task<double> Rate()
    {
        var dot = new Rectangle { Width = 1, Height = 1, Fill = new SolidColorBrush(Color.FromArgb(2, 0, 0, 0)), IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; root.Children.Add(dot);
        int n = 0; TimeSpan last = default; var sw = System.Diagnostics.Stopwatch.StartNew(); EventHandler tick = (_, e) => { var t = ((RenderingEventArgs)e).RenderingTime; if (t != last) { last = t; n++; } };
        dot.BeginAnimation(OpacityProperty, new DoubleAnimation(1, .2, TimeSpan.FromMilliseconds(200)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever }); CompositionTarget.Rendering += tick;
        await System.Threading.Tasks.Task.Delay(600); CompositionTarget.Rendering -= tick; root.Children.Remove(dot); return n / sw.Elapsed.TotalSeconds;
    }

    // ---------- Pauses ----------
    public static bool AllAsleep => All.All(d => d.Asleep);
    public static Desk Of(DependencyObject e) => GetWindow(e) as Desk ?? Main;
    /// Une appli en plein écran (un jeu) occupe un autre écran : les animations décoratives s'arrêtent partout, pour lui laisser le PC.
    bool Game()
    {
        if (All.Count < 2) return false; var f = Native.GetForegroundWindow(); if (All.Any(d => d.hwnd == f) || Native.WindowClass(f) is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;
        Native.GetWindowRect(f, out var r); return bounds.Any(b => r.L <= b.Left && r.T <= b.Top && r.R >= b.Right && r.B >= b.Bottom);
    }
}
