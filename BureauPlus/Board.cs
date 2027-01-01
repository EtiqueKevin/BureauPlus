using System.Threading.Tasks;
namespace BureauPlus;

/// Emplacement d'un groupe dans un affichage : on peut cliquer dessus et y déposer des icônes.
public abstract class GroupNode : Node { public abstract bool Target { set; } }

/// Une couche dessinée une seule fois ; elle suit ensuite son contour sans repasser par la mise en page.
class Pane : FrameworkElement
{
    readonly Geometry geo; readonly Brush fill;
    public Pane(Geometry g, Brush b) { geo = g; fill = b; IsHitTestVisible = false; }
    protected override void OnRender(DrawingContext dc) => dc.DrawGeometry(fill, null, geo);
}

/// Base commune des affichages (vertical, horizontal, 3D, console, mosaïque) : barre du bas, animations, économies d'énergie.
public abstract class Board : Grid
{
    public const int Max = 10;
    /// Nom enregistré, nom affiché, glyphe.
    public static readonly (string id, string name, string glyph)[] Layouts =
    {
        ("Libre", "Libre", "\uE8A9"), ("Sections", "Sections verticales", "\uE76F"), ("Horizontal", "Bandes horizontales", "\uE700"),
        ("Carrousel", "Carrousel 3D", "\uF158"), ("Console", "Console", "\uE7FC"), ("Mosaïque", "Mosaïque", "\uE80A")
    };
    public static bool On => Store.Cfg.Layout != "Libre";
    public static Board Create(double w, double h, string open) => Store.Cfg.Layout switch
    {
        "Horizontal" => new BandsView(w, h, open), "Carrousel" => new CarouselView(w, h, open), "Console" => new ConsoleView(w, h, open), "Mosaïque" => new MosaicView(w, h, open),
        _ => new SectionsView(w, h, open)
    };
    /// Garde l'élément sous forme d'image : ombres et textes ne sont plus recalculés pendant les animations.
    public static void Cache(UIElement e, double scale = 1) => e.CacheMode = new BitmapCache(VisualTreeHelper.GetDpi(Desk.I).DpiScaleX * scale) { SnapsToDevicePixels = true };

    public readonly double W, H; public readonly Canvas Fx = new() { IsHitTestVisible = false }; public DockBar Dock;
    /// Place prise par la barre, en bas ou en haut.
    public double Bottom => Store.Cfg.DockTop ? 30 : DockBar.Space;
    public double Top => Store.Cfg.DockTop ? DockBar.Space - 8 : 0;
    /// Dernier affichage créé : l'atelier abandonne les dessins destinés aux précédents.
    public volatile bool Dead;   // remplacé : ses images en attente sont abandonnées
    protected Board(double w, double h) { W = w; H = h; Width = w; Height = h; ClipToBounds = true; Background = Look.B("#0B0A12"); rest.Tick += (_, _) => Rested(); preview.Tick += (_, _) => { preview.Stop(); previewIn?.Invoke(); }; }
    /// À appeler à la fin du constructeur.
    protected void Finish() { Children.Add(Fx); SetZIndex(Fx, 40); Dock = new DockBar(W - 60); Children.Add(Dock); SetZIndex(Dock, 50); Settle(); }

    protected abstract IEnumerable<Tile> GroupTiles { get; }
    public IEnumerable<Tile> Tiles() => GroupTiles.Concat(Dock.Tiles);
    public abstract string OpenId { get; }
    public abstract void Click(GroupNode n, Point p);
    public virtual bool Collapse() => false;
    /// Flèches du clavier et molette.
    public virtual bool Nav(int dx, int dy) => false;
    public virtual void Rotate() { }
    protected virtual bool Warm() => false;

    public static List<Item> Groups => Store.Cfg.Items.Where(g => g.IsGroup && !g.Docked && !g.Hidden).OrderBy(g => g.Order).ToList();
    static readonly string[] Defaults = { "#5B7CFA", "#E84A6F", "#F2B134", "#C04DFF", "#1FB5A8", "#F2784B", "#27AE60" };
    public static Color TintOf(Item g, int i) => Look.C(string.IsNullOrEmpty(g.Color) ? Defaults[i % Defaults.Length] : g.Color);
    public static Color NightOf(Color tint) => Look.Mix(tint, Color.FromRgb(10, 9, 18), .84);

    // ---------- Aperçu au survol d'un jeu ----------
    readonly DispatcherTimer preview = new() { Interval = TimeSpan.FromMilliseconds(130) }; Action previewIn;
    public void Preview(Action a) { previewIn = a; preview.Stop(); preview.Start(); }

    // ---------- Mouvement : une seule valeur animée par affichage ----------
    static readonly DependencyProperty MoveProperty = DependencyProperty.Register("Move", typeof(double), typeof(Board), new PropertyMetadata(0.0, (d, e) => ((Board)d).Tick((double)e.NewValue)));
    Action<double> step; public volatile bool Busy; public bool Lite; long last, liteUntil; int late; bool collect;
    readonly Queue<Action> after = new(); readonly DispatcherTimer rest = new() { Interval = TimeSpan.FromMilliseconds(1000) };
#if SELFTEST
    public static readonly List<(WeakReference, WeakReference)> Alive = new();
    public static List<double> Trace;
#endif
    void Tick(double t)
    {
        if (step == null) return;
#if SELFTEST
        Trace?.Add(System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
#endif
        long now = Environment.TickCount64; if (last > 0 && now - last > 32) late++; last = now;
        step(t);
    }
    protected void Move(Action<double> s, int ms, IEasingFunction e)
    {
        Begin(); step = null; BeginAnimation(MoveProperty, null); step = s;
        BeginAnimation(MoveProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = e });
    }
    protected void Begin()
    {
        if (!Busy) { late = 0; if (Lite && Environment.TickCount64 > liteUntil) Lite = false; }
        Busy = true; last = 0; Boost(1100); rest.Interval = TimeSpan.FromMilliseconds(1000); rest.Stop(); rest.Start();
    }
    /// Pendant les animations seulement : priorité un peu plus haute que les programmes qui occupent le processeur.
    static bool boosted; static readonly DispatcherTimer calm = new() { Interval = TimeSpan.FromMilliseconds(500) };
    static Board() => calm.Tick += (_, _) => { calm.Stop(); if (!boosted) return; boosted = false; Priority(System.Diagnostics.ProcessPriorityClass.Normal); };
    public static void Boost(int ms)
    {
        if (!boosted) { boosted = true; Priority(System.Diagnostics.ProcessPriorityClass.AboveNormal); }
        calm.Stop(); calm.Interval = TimeSpan.FromMilliseconds(ms); calm.Start();
    }
    static void Priority(System.Diagnostics.ProcessPriorityClass c) { try { using var p = System.Diagnostics.Process.GetCurrentProcess(); p.PriorityClass = c; } catch { } }
    public void WhenIdle(Action a) { if (Busy) after.Enqueue(a); else a(); }
    public void Settle() { collect = true; if (!Busy) { rest.Interval = TimeSpan.FromMilliseconds(600); rest.Stop(); rest.Start(); } }
    void Rested()
    {
        rest.Stop();
        if (Busy)
        {
            Busy = false; Boost(200);
            if (late >= 4) { Lite = true; liteUntil = Environment.TickCount64 + 60000; }   // PC très chargé : effets allégés pendant une minute
            while (after.Count > 0) after.Dequeue()();
        }
        if (!IsLoaded) return;
        if (Warm()) { rest.Interval = TimeSpan.FromMilliseconds(150); rest.Start(); return; }
        if (collect) { collect = false; Task.Run(() => { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }); }   // rend tout de suite les images remplacées
    }

    public static readonly IEasingFunction Out = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut });
    static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }
    public static IEasingFunction Back(double a) => Frozen(new BackEase { Amplitude = a, EasingMode = EasingMode.EaseOut });
    public static DoubleAnimation Anim(double to, int ms, IEasingFunction e = null, int delay = 0) => new(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = e ?? Out, BeginTime = TimeSpan.FromMilliseconds(delay) };
    /// Prépare une couche sur la carte graphique avant qu'on en ait besoin (presque transparente, invisible à l'œil).
    public static void Prime(UIElement e) => e.BeginAnimation(OpacityProperty, new DoubleAnimation(.008, .008, TimeSpan.FromMilliseconds(90)) { FillBehavior = FillBehavior.Stop });
    /// Les icônes arrivent en cascade.
    public void Cascade(IReadOnlyList<Tile> l, int start = 130)
    {
        var back = Back(.5);
        for (int k = 0; k < l.Count; k++)
        {
            var t = l[k]; int delay = start + Math.Min(k * 24, 420); if (t.RenderTransform is not TranslateTransform { IsFrozen: false } m) t.RenderTransform = m = new TranslateTransform();
            t.Opacity = 0; var o = Anim(1, 220, null, delay); o.FillBehavior = FillBehavior.Stop; o.Completed += (_, _) => t.Opacity = 1; t.BeginAnimation(OpacityProperty, o);
            m.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(Lite ? 0 : 60, 0, TimeSpan.FromMilliseconds(420)) { BeginTime = TimeSpan.FromMilliseconds(delay), EasingFunction = back });
        }
    }

    /// Onde de choc colorée partant du clic ; elle traverse tout l'écran.
    public void Burst(Point p, Color tint, double power = 1)
    {
        double fd = 760 * power;
        var glow = new RadialGradientBrush(Look.A(Look.Mix(tint, Colors.White, .6), .7), Look.A(tint, 0)); glow.Freeze();
        var flash = new Ellipse { Width = fd, Height = fd, Fill = glow }; Canvas.SetLeft(flash, p.X - fd / 2); Canvas.SetTop(flash, p.Y - fd / 2);
        Fx.Children.Add(flash); var fa = Anim(0, 420); fa.Completed += (_, _) => Fx.Children.Remove(flash); flash.BeginAnimation(OpacityProperty, fa);
        for (int k = 0; k < (Lite ? 1 : 2); k++)
        {
            double d = (1000 + k * 360) * power; var st = new ScaleTransform(.02, .02);
            var ring = new Ellipse { Width = d, Height = d, Stroke = Look.B(k == 1 ? Colors.White : Look.Mix(tint, Colors.White, .4)), StrokeThickness = 9 - k * 4, RenderTransformOrigin = new(.5, .5), RenderTransform = st };
            Canvas.SetLeft(ring, p.X - d / 2); Canvas.SetTop(ring, p.Y - d / 2); Fx.Children.Add(ring);
            st.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(1, 620, null, k * 90)); st.BeginAnimation(ScaleTransform.ScaleYProperty, Anim(1, 620, null, k * 90));
            var a = Anim(0, 620, null, k * 90); a.Completed += (_, _) => Fx.Children.Remove(ring); ring.BeginAnimation(OpacityProperty, a);
        }
    }
    public void LaunchFx(Tile t)
    {
        if (Dock.Tiles.Contains(t)) { Dock.Bounce(t); return; }
        int i = Math.Max(0, Groups.FindIndex(g => g.Id == t.It.Parent)); Burst(t.TranslatePoint(new(t.Width / 2, t.Height / 3), this), i < Groups.Count ? TintOf(Groups[i], i) : Look.C(Store.T.Accent), .55);
    }

    /// Retire les anciens fonds une fois le nouveau affiché. Rien ne doit garder de lien vers eux ensuite, sinon ils restent tous en mémoire.
    protected static void After(ArtLayer fresh, UIElementCollection host, List<UIElement> old)
    {
        fresh.Ready = () =>
        {
            fresh.Ready = null; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(480) };
            t.Tick += (_, _) => { t.Stop(); foreach (var o in old) host.Remove(o); old.Clear(); }; t.Start();
        };
    }

    // ---------- Textes ----------
    public static TextBlock Text(string s, double size, FontWeight w, double opacity = 1) => new()
    {
        Text = s, FontFamily = new("Segoe UI Variable Display"), FontWeight = w, FontSize = size, Foreground = Brushes.White, Opacity = opacity, TextTrimming = TextTrimming.CharacterEllipsis, IsHitTestVisible = false
    };
    public static TextBlock Title(string s, double size) { var t = Text(s.ToUpperInvariant(), size, FontWeights.Black); t.Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 1, Opacity = .7 }; return t; }
    public static string Count(Item g) { int n = Store.Children(g).Count(); return n == 0 ? "Glisse des icônes ici" : n == 1 ? "1 icône" : n + " icônes"; }
    /// Titre complet : symbole, nom, trait de couleur et nombre d'icônes.
    public static StackPanel Head(Item g, Color tint, double size, HorizontalAlignment side, bool count = true)
    {
        var head = new StackPanel { IsHitTestVisible = false }; var title = Title(g.Label, size); title.HorizontalAlignment = side;
        if (!string.IsNullOrEmpty(g.Symbol)) { var gl = Look.Glyph(g.Symbol, size * .72, Look.B(Look.Mix(tint, Colors.White, .35))); gl.Margin = new(0, 0, 0, 4); gl.HorizontalAlignment = side; head.Children.Add(gl); }
        head.Children.Add(title); head.Children.Add(new Rectangle { Width = size * 1.65, Height = 4, RadiusX = 2, RadiusY = 2, Fill = Look.B(tint), Margin = new(0, 6, 0, 6), HorizontalAlignment = side });
        if (count) { var c = Text(Count(g), Math.Max(11.5, size * .34), FontWeights.SemiBold, .85); c.HorizontalAlignment = side; c.Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 0, Opacity = .9 }; head.Children.Add(c); }
        head.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return head;
    }

    // ---------- Groupes ----------
    /// Première activation : chaque groupe devient une section, « autres » en dernier.
    public static void Setup(string layout)
    {
        var cfg = Store.Cfg; cfg.Layout = layout; if (!On) return;
        if (!cfg.Items.Any(i => i.IsGroup)) Organizer.AutoGroup("Zone", false, true);
        if (cfg.SectionsReady) return; cfg.SectionsReady = true; var misc = Misc;
        int k = 0; foreach (var g in cfg.Items.Where(i => i.IsGroup && !i.Hidden).OrderBy(g => g == misc ? 1 : 0).ThenBy(g => Math.Round(g.Y / 60)).ThenBy(g => g.X).ToList()) g.Order = k++;
    }
    /// La section « autres » : celle qui reçoit tout ce qui n'est rangé nulle part.
    public static Item Misc => Groups.FirstOrDefault(g => g.Id == Store.Cfg.MiscId) ?? Groups.FirstOrDefault(g => g.Label.Trim().ToLowerInvariant() is "autre" or "autres" or "divers");
    static int Last => Store.Cfg.Items.Where(i => i.IsGroup).Select(i => i.Order).DefaultIfEmpty(-1).Max() + 1;
    /// Aucune icône ne doit rester invisible : anciens groupes de la barre et icônes seules redeviennent visibles dans une section.
    public static void Normalize()
    {
        foreach (var g in Store.Cfg.Items.Where(i => i.IsGroup && i.Docked).OrderBy(i => i.Order).ToList()) { g.Order = Last; g.Docked = false; }
        var loose = Organizer.Roots.Where(i => i.Kind == "file").OrderBy(i => i.Order).ThenBy(i => i.Label).ToList(); if (loose.Count == 0) return;
        var m = Misc; if (m == null) { int at = Last; m = Organizer.NewGroup("autres", Array.Empty<Item>(), "Zone"); m.Order = at; }
        Store.Cfg.MiscId = m.Id; foreach (var i in loose) Organizer.Join(i, m);
    }
    /// Une nouvelle section se place à la fin, mais avant « autres » si elle ferme la marche.
    public static void Append(Item g)
    {
        var l = Groups.Where(x => x != g).ToList(); var m = Misc; l.Insert(l.Count > 0 && l[^1] == m ? l.Count - 1 : l.Count, g); for (int k = 0; k < l.Count; k++) l[k].Order = k;
    }
}

/// Place les icônes d'un groupe : grille, liste ou quinconce.
public static class IconField
{
    public class Plan { public double Size, CellW, CellH, Width, Height; public List<Point> At = new(); public string Style; public double Font; }
    public static Plan Fit(int n, double w, double h, double size, double font, string style, bool balance = false, int maxCols = 9, bool left = false)
    {
        var p = new Plan { Style = style, Font = font }; double s = style == "Liste" ? Math.Min(size, 40) : size; int cols, rows;
        while (true)
        {
            if (style == "Liste") { p.CellH = s + 12; cols = Math.Clamp((int)(w / 250), 1, 3); p.CellW = Math.Min(260, w / cols); }
            else { p.CellW = Math.Max(66, s + (s > 66 ? 46 : 32)); p.CellH = s + font * 2.75 + (s > 66 ? 24 : 16); cols = Math.Clamp((int)(w / p.CellW), 1, maxCols); }
            rows = Rows(n, cols, style); if (rows * p.CellH <= h || s <= 24) break; s -= 2;
        }
        if (balance && n > cols && style == "Grille") { cols = (int)Math.Ceiling(n / (double)rows); rows = Rows(n, cols, style); }
        p.Size = s; p.Width = Math.Min(cols, Math.Max(1, n)) * p.CellW; p.Height = Math.Max(1, rows) * p.CellH;
        bool stag = style == "Quinconce" && cols > 1;
        for (int k = 0, r = 0; k < n; r++)
        {
            int cap = stag && r % 2 == 1 ? cols - 1 : cols, inRow = Math.Min(cap, n - k);
            double x0 = style == "Liste" || left ? 0 : (p.Width - inRow * p.CellW) / 2;
            for (int c = 0; c < inRow; c++, k++) p.At.Add(new(x0 + c * p.CellW, r * p.CellH));
        }
        return p;
    }
    static int Rows(int n, int cols, string style)
    {
        if (style != "Quinconce" || cols < 2) return (int)Math.Ceiling(n / (double)cols);
        int r = 0; for (int k = 0; k < n; r++) k += r % 2 == 1 ? cols - 1 : cols; return r;
    }
    /// Dans une vignette gardée en image : dessinée une seule fois.
    static readonly Effect LabelShadow = Shadow(); static Effect Shadow() { var e = new DropShadowEffect { BlurRadius = 5, ShadowDepth = 0, Opacity = 1, Color = Colors.Black }; e.Freeze(); return e; }
    public static Tile Make(Item it, Plan p)
    {
        var t = new Tile(it, false, p.CellW, p.CellH, p.Size); var l = t.Label; l.FontSize = p.Font; l.Foreground = Brushes.White; l.Effect = LabelShadow; l.Visibility = Visibility.Visible; l.Opacity = 1; l.MaxHeight = p.Font * 2.75; l.Margin = new(2, p.Size + 10, 2, 0);
        if (p.Style == "Liste")
        {
            t.Art.HorizontalAlignment = HorizontalAlignment.Left; t.Art.VerticalAlignment = VerticalAlignment.Center; t.Art.Margin = new(6, 0, 0, 0);
            l.TextAlignment = TextAlignment.Left; l.VerticalAlignment = VerticalAlignment.Center; l.Margin = new(p.Size + 18, 0, 4, 0); l.FontSize = p.Font + 1.5; l.MaxHeight = (p.Font + 1.5) * 2.7;
        }
        t.RenderTransform = new TranslateTransform(); Board.Cache(t); return t;
    }
}

public enum Fade { Down, Card, Left, Hero, Blur, None }

/// Illustration d'un groupe : affiche Steam, image choisie ou mur d'icônes. Composée une fois, hors du thread d'affichage, puis fondue.
public class ArtLayer : Canvas
{
    readonly Board view; readonly Geometry geo; readonly TranslateTransform move; readonly double w, h; readonly bool wide; readonly Fade fade; readonly Color tint, night; readonly List<Item> arts; readonly Item g;
    Item shown; int loadId; public Action Ready; public bool IsWall => arts.Count == 0 && string.IsNullOrEmpty(g.BgPath);
    public ArtLayer(Board v, Item group, Color t, double width, double height, Geometry contour, TranslateTransform m, bool useWide, Fade f)
    {
        view = v; g = group; w = width; h = height; geo = contour; move = m; wide = useWide; fade = f; tint = t; night = Board.NightOf(t); IsHitTestVisible = false;
        arts = Store.Children(g).Where(x => GameArt.Of(x).tall != null).ToList();
        if (!string.IsNullOrEmpty(g.BgPath)) Bake(H => Decode(g.BgPath, H), null); else if (arts.Count > 0) Show(arts[0]); else Wall();
    }
    public void Show(Item i) { if (i == shown || !string.IsNullOrEmpty(g.BgPath)) return; var a = GameArt.Of(i); if (a.tall == null) return; shown = i; var p = wide ? a.wide : a.tall; Bake(H => Decode(p, H), null); }
    public bool Next() { if (arts.Count < 2 || !string.IsNullOrEmpty(g.BgPath)) return false; Show(arts[(arts.IndexOf(shown) + 1) % arts.Count]); return true; }

    /// Ce thread a sa propre boucle de messages : sans elle, WPF n'y libère jamais les images temporaires.
    static readonly System.Windows.Threading.Dispatcher painter = StartPainter();
    static System.Windows.Threading.Dispatcher StartPainter()
    {
        System.Windows.Threading.Dispatcher d = null; using var ready = new System.Threading.ManualResetEventSlim();
        var th = new System.Threading.Thread(() => { d = System.Windows.Threading.Dispatcher.CurrentDispatcher; ready.Set(); System.Windows.Threading.Dispatcher.Run(); }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal };
        th.SetApartmentState(System.Threading.ApartmentState.STA); th.Start(); ready.Wait(); return d;
    }
    /// Exécute un dessin sur l'atelier, jamais pendant une animation, puis rend l'image quand rien ne bouge.
    public static void Paint(Board v, Func<BitmapSource> draw, Action<BitmapSource> done)
    {
        var ui = v.Dispatcher;
        painter.BeginInvoke(() =>
        {
            try { while (v.Busy && !v.Dead) System.Threading.Thread.Sleep(40); if (v.Dead) return; var b = draw(); if (b != null) ui.BeginInvoke(() => v.WhenIdle(() => done(b))); }
            catch { }   // une image illisible ne doit pas arrêter l'atelier
        });
    }
    void Bake(Func<int, BitmapSource> src, List<BitmapSource> wall)
    {
        int id = ++loadId; double z = VisualTreeHelper.GetDpi(Desk.I).DpiScaleX;
        Paint(view, () => id != loadId ? null : Compose(src?.Invoke(fade == Fade.Blur ? 200 : (int)(h * z)), wall, w, h, z, tint, night, fade), b => { if (id == loadId) Swap(b); });
    }
    public static BitmapSource Compose(BitmapSource src, List<BitmapSource> wall, double w, double h, double z, Color tint, Color night, Fade fade)
    {
        if (fade == Fade.Blur) z = Math.Min(z, .5);   // fond flou : une petite image suffit
        if (fade == Fade.Blur && src != null) src = Soften(src, w / 6, h / 6);
        var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, fade == Fade.Blur ? BitmapScalingMode.Linear : BitmapScalingMode.HighQuality); var all = new Rect(0, 0, w, h);
        using (var dc = v.RenderOpen())
        {
            dc.DrawRectangle(Look.Grad(Look.Mix(tint, Color.FromRgb(16, 14, 28), .45), night, 80), null, all);
            if (src != null) { double f = Math.Max(w / src.PixelWidth, h / src.PixelHeight), iw = src.PixelWidth * f, ih = src.PixelHeight * f; dc.DrawImage(src, new Rect((w - iw) / 2, (h - ih) * .35, iw, ih)); }
            else if (wall?.Count > 0)
            {
                dc.PushOpacity(fade == Fade.Blur ? .16 : .5); dc.PushTransform(new RotateTransform(-14, w / 2, h / 2)); const double s = 104, gap = 30; int k = 0;
                for (double y = -160, r = 0; y < h + 60; y += s + gap, r++) for (double x = -200 + r % 2 * 67; x < w + 160; x += s + gap)
                { var i = wall[(k++ + (int)r) % wall.Count]; double f = s / Math.Max(i.PixelWidth, i.PixelHeight), iw = i.PixelWidth * f, ih = i.PixelHeight * f; dc.DrawImage(i, new Rect(x + (s - iw) / 2, y + (s - ih) / 2, iw, ih)); }
                dc.Pop(); dc.Pop();
            }
            void Veil(double x, double y, params (double, double)[] stops) { var b = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(x, y) }; foreach (var (o, a) in stops) b.GradientStops.Add(new(Look.A(night, a), o)); dc.DrawRectangle(b, null, all); }
            switch (fade)
            {
                case Fade.Down: Veil(0, 1, (0, Store.Cfg.TitleTop ? .8 : .35), (.16, Store.Cfg.TitleTop ? .62 : .06), (.34, .05), (.4, .14), (.64, .84), (1, .97)); break;
                case Fade.Card: Veil(0, 1, (0, .72), (.3, .3), (.5, .2), (1, .94)); break;
                case Fade.Left: Veil(1, 0, (0, .94), (.3, .62), (.62, .28), (1, .5)); break;
                case Fade.Hero: Veil(0, 1, (0, .7), (.2, .12), (.45, .2), (.8, .92), (1, .98)); Veil(1, 0, (0, .7), (.5, 0), (1, 0)); break;
                case Fade.Blur: Veil(0, 1, (0, .72), (.5, .6), (1, .92)); break;
            }
        }
        return Render(v, w, h, z, false);
    }
    /// Flou calculé une fois, en tout petit ; agrandi ensuite sans coût.
    static BitmapSource Soften(BitmapSource s, double w, double h)
    {
        var v = new DrawingVisual { Effect = new BlurEffect { Radius = 14 } }; double f = Math.Max(w / s.PixelWidth, h / s.PixelHeight) * 1.25, iw = s.PixelWidth * f, ih = s.PixelHeight * f; using (var dc = v.RenderOpen()) dc.DrawImage(s, new Rect((w - iw) / 2, (h - ih) / 2, iw, ih));
        return Render(v, w, h, 1, false);
    }
    public static BitmapSource Render(DrawingVisual v, double w, double h, double z, bool alpha)
    {
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(w * z), (int)Math.Ceiling(h * z), 96 * z, 96 * z, PixelFormats.Pbgra32); bmp.Render(v);
        int stride = bmp.PixelWidth * 4; var px = System.Buffers.ArrayPool<byte>.Shared.Rent(stride * bmp.PixelHeight);
        try
        {
            bmp.CopyPixels(px, stride, 0); bmp.Clear();   // copie simple : ne garde pas en vie l'image de travail
            var res = BitmapSource.Create(bmp.PixelWidth, bmp.PixelHeight, 96 * z, 96 * z, alpha ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, px, stride); res.Freeze(); return res;
        }
        finally { System.Buffers.ArrayPool<byte>.Shared.Return(px); }
    }
    public static BitmapSource Decode(string p, int h)
    {
        try
        {
            using var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var ms = new MemoryStream(); fs.CopyTo(ms); ms.Position = 0; var b = new BitmapImage();
            b.BeginInit(); b.StreamSource = ms; b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelHeight = h; b.EndInit(); b.Freeze(); return b;
        }
        catch { return null; }
    }
    void Swap(BitmapSource src)
    {
        var brush = new ImageBrush(src) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, w, h), Stretch = Stretch.Fill }; if (move != null) brush.Transform = move;
        var p = new Pane(geo, brush); var old = Children.Cast<UIElement>().ToList(); Children.Add(p);
#if SELFTEST
        Board.Alive.Add((new(src), new(p)));
#endif
        var a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(old.Count == 0 ? 200 : 420)) { FillBehavior = FillBehavior.Stop };
        a.Completed += (_, _) =>
        {
            foreach (var o in old) Children.Remove(o); old.Clear();
            p.BeginAnimation(OpacityProperty, null);   // rompt la chaîne nouvelle affiche -> ancienne affiche
        };
        p.BeginAnimation(OpacityProperty, a); Ready?.Invoke(); view.Settle();
    }
    /// Sans affiche de jeu : un mur incliné fait avec les icônes du groupe.
    void Wall()
    {
        Bake(null, null); WallOf(g, l => Bake(null, l));
    }
    public static void WallOf(Item g, Action<List<BitmapSource>> done)
    {
        var kids = Store.Children(g).Where(i => i.Kind == "file").Take(24).ToList(); var got = new SortedDictionary<int, BitmapSource>();
        var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; wait.Tick += (_, _) => { wait.Stop(); done(got.Values.ToList()); };
        for (int k = 0; k < kids.Count; k++)
        {
            int n = k; var it = kids[k]; bool custom = !string.IsNullOrEmpty(it.IconPath);
            Icons.Load(custom ? it.IconPath : it.Path, custom, d => { got[n] = d.Bmp; wait.Stop(); wait.Start(); });
        }
    }
}
