namespace BureauPlus;

/// Barre : raccourcis choisis (des copies, l'icône d'origine reste dans sa section) et modules au choix.
public class DockBar : Node
{
    public static readonly string[] AllModules = { "Affichages", "Musique", "Météo", "Système", "GitHub", "Widgets", "Heure" }; public static readonly string[] Styles = { "Pilule", "Îlots", "Pleine largeur" };
    static double S => Math.Clamp(Store.Cfg.DockSize, 30, 80); static bool Full => Store.Cfg.DockStyle == "Pleine largeur"; public static double Space => S + (Full ? 38 : 58);
    public readonly List<Tile> Tiles = new(); readonly TextBlock time = new(), date = new(); readonly Border over; readonly StackPanel pins = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent }; double cell; double mouse;

    public static List<Item> Pinned => Store.Cfg.Pins.Distinct().Select(Store.Find).Where(i => i != null && !i.IsGroup && !i.Hidden && !i.Missing).ToList();
    /// Ajoute ou déplace des raccourcis ; index compté sans les icônes déplacées, -1 = à la fin.
    public static void Pin(IEnumerable<Item> items, int at = -1)
    {
        var add = items.Where(i => i.Kind == "file").Select(i => i.Id).Distinct().ToList(); var shown = Pinned.Select(i => i.Id).Where(i => !add.Contains(i)).ToList();
        var next = at >= 0 && at < shown.Count ? shown[at] : null; var l = Store.Cfg.Pins; l.RemoveAll(add.Contains); l.InsertRange(next == null ? l.Count : l.IndexOf(next), add);
    }
    public static void Unpin(IEnumerable<Item> items) { var ids = items.Select(i => i.Id).ToHashSet(); Store.Cfg.Pins.RemoveAll(ids.Contains); }
    public int IndexAt(double x, ICollection<Item> moving) => Tiles.Where(t => !moving.Contains(t.It)).Count(t => t.TranslatePoint(new(t.Width / 2, 0), this).X < x);

    public DockBar(double maxW)
    {
        var mods = Store.Cfg.DockModules; bool Has(string m) => mods.Contains(m); double s = S, h = s + 26; var list = Pinned; int n = list.Count; bool top = Store.Cfg.DockTop;

        var left = Side(); var right = Side(); if (Has("Affichages")) left.Children.Add(Mod(Look.Glyph("\uE8A9", 18, Brushes.White), () => Desk.I.PickLayout(this), "Changer d'affichage"));
        if (Has("Musique")) left.Children.Add(Music()); if (Has("Météo")) right.Children.Add(Sky()); if (Has("Système")) right.Children.Add(Load()); if (Has("GitHub")) right.Children.Add(Git());
        if (Has("Widgets")) right.Children.Add(Mod(Look.Glyph("\uE71D", 18, Brushes.White), Desk.I.TogglePanel, "Widgets"));
        if (Has("Heure"))
        {
            var clock = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 0, 8, 0), IsHitTestVisible = false }; time.FontSize = 20; time.FontWeight = FontWeights.SemiBold; date.FontSize = 11; date.Opacity = .75;
            foreach (var t in new[] { time, date }) { t.Foreground = Brushes.White; t.HorizontalAlignment = HorizontalAlignment.Center; clock.Children.Add(t); } right.Children.Add(clock);
        }
        double Wide(Panel p, double more) { p.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return p.DesiredSize.Width + more; }
        double lw = Wide(left, Has("Musique") ? 320 : 0), rw = Wide(right, 30), sides = lw + rw; cell = Math.Clamp((maxW - sides - 90) / Math.Max(1, n), 24, s + 14); double art = Math.Min(s, cell * .78);
        // Raccourcis au milieu de l'écran si la place le permet, sinon au milieu de l'espace restant.
        GridLength edgeW = Math.Max(lw, rw) * 2 + cell * n + 90 < maxW ? new(1, GridUnitType.Star) : GridLength.Auto, midW = edgeW.IsAuto ? new(1, GridUnitType.Star) : GridLength.Auto;
        foreach (var i in list)
        {
            var t = new Tile(i, false, cell, art + 10, art) { ToolTip = i.Label, NoHover = Store.Cfg.DockWave, RenderTransformOrigin = new(.5, top ? 0 : 1) }; t.Label.Visibility = Visibility.Collapsed; ToolTipService.SetInitialShowDelay(t, 250); ToolTipService.SetPlacement(t, top ? PlacementMode.Bottom : PlacementMode.Top);
            t.RenderTransform = new TransformGroup { Children = { new ScaleTransform(1, 1), new TranslateTransform(), new TranslateTransform() } }; Board.Cache(t, Store.Cfg.DockWave ? 1.5 : 1); Tiles.Add(t); pins.Children.Add(t);
        }
        if (n == 0) pins.Children.Add(new TextBlock { Text = "Glisse ici tes raccourcis", Foreground = Look.B("#A0FFFFFF"), FontSize = 13, Padding = new(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false });
        if (Store.Cfg.DockWave && n > 0) { pins.MouseMove += (_, e) => { mouse = e.GetPosition(pins).X; Wave(); }; pins.MouseEnter += (_, e) => { mouse = e.GetPosition(pins).X; Board.Boost(400); BeginAnimation(SwellProperty, Board.Anim(1, 130)); }; pins.MouseLeave += (_, _) => { Board.Boost(400); BeginAnimation(SwellProperty, Board.Anim(0, 170)); }; }
        over = new Border { CornerRadius = new(18), BorderThickness = new(3), BorderBrush = Look.B(Store.T.Accent), IsHitTestVisible = false, Visibility = Visibility.Collapsed }; var middle = new Grid { Children = { pins, over } };
        VerticalAlignment = top ? VerticalAlignment.Top : VerticalAlignment.Bottom; double edge = Full ? 0 : 14; Margin = new(0, top ? edge : 0, 0, top ? 0 : edge);
        if (Store.Cfg.DockStyle == "Îlots")
        {
            Width = maxW; ColumnDefinitions.Add(new() { Width = edgeW }); ColumnDefinitions.Add(new() { Width = midW }); ColumnDefinitions.Add(new() { Width = edgeW });
            void Isle(Panel p, int c, HorizontalAlignment a) { if (p != middle && p.Children.Count == 0) return; var g = Plate(p, h, new(h / 2.4)); g.HorizontalAlignment = a; SetColumn(g, c); Children.Add(g); } Isle(left, 0, HorizontalAlignment.Left); Isle(middle, 1, HorizontalAlignment.Center); Isle(right, 2, HorizontalAlignment.Right);
        }
        else if (Full)
        {
            Width = maxW + 60; var g = new Grid(); g.ColumnDefinitions.Add(new() { Width = edgeW }); g.ColumnDefinitions.Add(new() { Width = midW }); g.ColumnDefinitions.Add(new() { Width = edgeW });
            left.HorizontalAlignment = HorizontalAlignment.Left; right.HorizontalAlignment = HorizontalAlignment.Right; middle.HorizontalAlignment = HorizontalAlignment.Center; SetColumn(middle, 1); SetColumn(right, 2); foreach (var x in new UIElement[] { left, middle, right }) g.Children.Add(x); Children.Add(Plate(g, h - 2, new(0)));
        }
        else
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal }; void Put(Panel p) { if (p != middle && p.Children.Count == 0) return; if (row.Children.Count > 0) row.Children.Add(new Rectangle { Width = 1, Height = s * .7, Fill = Look.B("#40FFFFFF"), Margin = new(6, 0, 6, 0) }); row.Children.Add(p); }
            Put(left); Put(middle); Put(right); Children.Add(Plate(row, h, new(22))); HorizontalAlignment = HorizontalAlignment.Center;
        }
        Tick();
    }
    static StackPanel Side() => new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    /// L'ombre doit être DANS le cache, sinon elle est recalculée à chaque image.
    static Grid Plate(UIElement content, double h, CornerRadius r)
    {
        var plate = new Border { CornerRadius = r, Background = Look.Grad(Look.A(Color.FromRgb(30, 28, 44), .86), Look.A(Color.FromRgb(14, 13, 21), .9), 90), BorderBrush = Look.B("#38FFFFFF"), BorderThickness = new(1), Effect = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 4, Direction = 270, Opacity = .55 } };
        var back = new Grid { Children = { plate }, IsHitTestVisible = false }; Board.Cache(back); return new Grid { Height = h, Background = Brushes.Transparent, Children = { back, new Border { Padding = new(12, 0, 12, 0), Child = content } } };
    }
    static Button Mod(object content, Action a, string name) { var b = Cards.Flat(content, a, name, 9); b.VerticalAlignment = VerticalAlignment.Center; return b; }

    // ---------- Vague façon macOS ----------
    static readonly DependencyProperty SwellProperty = DependencyProperty.Register("Swell", typeof(double), typeof(DockBar), new PropertyMetadata(0.0, (d, _) => ((DockBar)d).Wave()));
    void Wave()
    {
        double a = (double)GetValue(SwellProperty); var k = new double[Tiles.Count]; double total = 0; for (int i = 0; i < k.Length; i++) { double d = Math.Abs(mouse - (i + .5) * cell) / (cell * 2.3), c = d < 1 ? Math.Cos(d * Math.PI / 2) : 0; k[i] = .5 * a * c * c; total += k[i]; }
        double x = -total * cell / 2; for (int i = 0; i < k.Length; i++) { var g = (TransformGroup)Tiles[i].RenderTransform; var s = (ScaleTransform)g.Children[0]; s.ScaleX = s.ScaleY = 1 + k[i]; ((TranslateTransform)g.Children[1]).X = x + k[i] * cell / 2; x += k[i] * cell; }
    }
    /// Petit saut au lancement.
    public void Bounce(Tile t)
    {
        double up = Store.Cfg.DockTop ? 1 : -1; var a = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(760), FillBehavior = FillBehavior.Stop }; foreach (var (ms, y) in new[] { (190, 22.0), (380, 0), (560, 10), (760, 0) }) a.KeyFrames.Add(new SplineDoubleKeyFrame(up * y, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), y > 0 ? new KeySpline(0, .6, .4, 1) : new KeySpline(.6, 0, 1, .4)));
        ((TranslateTransform)((TransformGroup)t.RenderTransform).Children[2]).BeginAnimation(TranslateTransform.YProperty, a);
    }

    // ---------- Modules ----------
    /// Un simple cadre et non un bouton : sinon chaque clic sur ses boutons compterait aussi comme un clic sur l'ensemble.
    FrameworkElement Music()
    {
        var f = Feeds.Media; double a = Math.Min(38, S - 4); var art = new Border { Width = a, Height = a, CornerRadius = new(8), Margin = new(0, 0, 10, 0) }; var t = Cards.T("", 12.5, true); var r = Cards.T("", 11, false, Look.B("#A8FFFFFF")); var play = Look.Glyph("", 16, Brushes.White); t.MaxWidth = r.MaxWidth = 130;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { art, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { t, r } }, Cards.Flat(Look.Glyph("\uE892", 13, Brushes.White), () => f.Do("prev"), "Précédent"), Cards.Flat(play, () => f.Do("play"), "Lecture / pause"), Cards.Flat(Look.Glyph("\uE893", 13, Brushes.White), () => f.Do("next"), "Suivant"), Cards.Flat(Look.Glyph("\uE8A7", 13, Brushes.White), f.Open, "Ouvrir l'application") } }; var b = new Border { Child = row, Padding = new(4), VerticalAlignment = VerticalAlignment.Center };
        f.Attach(b, () => { b.Visibility = f.Track == null ? Visibility.Collapsed : Visibility.Visible; if (f.Track == null) return; t.Text = f.Track; r.Text = string.IsNullOrEmpty(f.Artist) ? f.App : f.Artist; play.Text = f.Playing ? "\uE769" : "\uE768"; art.Background = f.Art == null ? Look.B("#30FFFFFF") : new ImageBrush(f.Art) { Stretch = Stretch.UniformToFill }; });
        return b;
    }
    static Button Sky()
    {
        var f = Feeds.Weather; var i = Cards.T("", 20); i.FontFamily = new("Segoe UI Emoji"); var t = Cards.T("", 15, true); t.Margin = new(7, 0, 0, 0); var b = Mod(new StackPanel { Orientation = Orientation.Horizontal, Children = { i, t } }, () => { if (string.IsNullOrEmpty(Links.City)) App.OpenSettings(8); else Desk.I.TogglePanel(); }, "Météo");
        f.Attach(b, () => { i.Text = f.Temp == null ? "☁" : WeatherFeed.Sky(f.Code, f.Night).icon; t.Text = f.Temp == null ? "–" : Math.Round(f.Temp.Value) + "°"; b.ToolTip = f.Temp == null ? f.Error ?? "Météo" : $"{Links.City} : {WeatherFeed.Sky(f.Code, f.Night).text}"; }); return b;
    }
    static Button Load()
    {
        var f = Feeds.System; var g = new StackPanel { Width = 74 }; (TextBlock, Border) Bar(string n) { var v = Cards.T("", 10.5); v.HorizontalAlignment = HorizontalAlignment.Right; var fill = new Border { Height = 3, Background = Look.B(Store.T.Accent), CornerRadius = new(1.5), HorizontalAlignment = HorizontalAlignment.Left }; g.Children.Add(new Grid { Children = { Cards.T(n, 10.5, true, Look.B("#A8FFFFFF")), v } }); g.Children.Add(new Grid { Margin = new(0, 1, 0, 3), Children = { new Border { Height = 3, Background = Look.B("#1EFFFFFF"), CornerRadius = new(1.5) }, fill } }); return (v, fill); }
        var c = Bar("CPU"); var r = Bar("RAM"); var b = Mod(g, Desk.I.TogglePanel, "Système"); f.Attach(b, () => { c.Item1.Text = $"{f.Cpu:P0}"; c.Item2.Width = 74 * Math.Clamp(f.Cpu, 0, 1); r.Item1.Text = $"{f.Ram:P0}"; r.Item2.Width = 74 * Math.Clamp(f.Ram, 0, 1); }); return b;
    }
    static Button Git()
    {
        var f = Feeds.Git; var t = Cards.T("", 14, true); t.Margin = new(7, 0, 0, 0); var b = Mod(new StackPanel { Orientation = Orientation.Horizontal, Children = { Look.Glyph("\uE943", 17, Brushes.White), t } }, () => { if (!GitFeed.Ready) App.OpenSettings(8); else Desk.I.TogglePanel(); }, "GitHub");
        f.Attach(b, () => { t.Text = f.Login == null ? "–" : $"{f.Reviews.Count} · {f.Mine.Count}"; t.Foreground = f.Reviews.Count > 0 ? Look.B("#F2B134") : Brushes.White; b.ToolTip = f.Login == null ? f.Error ?? "Connecter GitHub" : $"{f.Reviews.Count} à relire, {f.Mine.Count} pull request(s) ouverte(s)"; }); return b;
    }
    public bool Target { set => over.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
    public void Tick() { var n = DateTime.Now; time.Text = n.ToString("HH:mm"); date.Text = n.ToString("ddd d MMM", new System.Globalization.CultureInfo("fr-FR")); }
}
