using System.Text.RegularExpressions;
using System.Threading.Tasks;
namespace BureauPlus;

/// Retrouve les affiches que Steam garde déjà sur le disque (rien n'est téléchargé).
public static class GameArt
{
    static readonly Dictionary<string, (string tall, string wide)> found = new();
    static string lib;
    static readonly Dictionary<string, int?> ids = new();
#if SELFTEST
    public static void Fake(string path, string tall, string wide) => found[path] = (tall, wide);
#endif
    /// Numéro Steam d'un raccourci, ou rien.
    public static int? IdOf(Item i)
    {
        if (!i.IsDisk) return null; if (ids.TryGetValue(i.Path, out var r)) return r;
        try { var m = Regex.Match(Organizer.Target(i.Path) ?? "", @"steam://(?:run|rungameid)/(\d+)"); if (m.Success && int.TryParse(m.Groups[1].Value, out var n)) r = n; } catch { }
        return ids[i.Path] = r;
    }
    public static (string tall, string wide) Of(Item i)
    {
        if (!i.IsDisk) return default;
        if (found.TryGetValue(i.Path, out var r)) return r;
        try
        {
            var m = Regex.Match(Organizer.Target(i.Path), @"steam://(?:run|rungameid)/(\d+)");
            if (m.Success)
            {
                lib ??= Path.Combine(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", "") as string ?? "", "appcache", "librarycache");
                var dir = Path.Combine(lib, m.Groups[1].Value);
                var files = Directory.Exists(dir) ? Directory.GetFiles(dir, "library_*.jpg", SearchOption.AllDirectories) : Directory.GetFiles(lib, m.Groups[1].Value + "_library_*.jpg");
                string F(string n) => files.FirstOrDefault(f => f.EndsWith(n, StringComparison.OrdinalIgnoreCase));
                r = (F("library_600x900.jpg") ?? F("library_capsule.jpg"), F("library_hero.jpg"));
                r = (r.tall ?? r.wide, r.wide ?? r.tall);
            }
        }
        catch { r = default; }
        return found[i.Path] = r;
    }
}

/// Un grand panneau vertical incliné, illustré par les jeux du groupe.
public class Section : GroupNode
{
    public const double Slant = 64;
    public double Flex = 1;
    public readonly List<Tile> Small = new(), Big = new();
    public readonly Color Tint;

    readonly SectionsView view; readonly double W, H; readonly int index, count;
    readonly TranslateTransform mid = new(), tallX = new(), wideX = new(), edgeX = new(); readonly Canvas small = new(), big = new() { Opacity = 0, IsHitTestVisible = false };
    readonly ArtLayer tall, wide; readonly double tallW, wideW;
    readonly LineSegment gTr = new(), gBr = new(), gBl = new(); readonly PathFigure fig; readonly PathGeometry geo;   // contour commun à toutes les couches
    readonly Pane dim, over; readonly Grid side;

    public Section(SectionsView v, Item g, int i, int n, double w, double h)
    {
        view = v; It = g; index = i; count = n; W = w; H = h; Width = w; Height = h; Tint = Board.TintOf(g, i); var night = Board.NightOf(Tint);
        fig = new PathFigure(new(), new PathSegment[] { gTr, gBr, gBl }, true); geo = new PathGeometry(new[] { fig });
        double share = n == 1 ? 1 : SectionsView.Share; wideW = Math.Min(w, w * share + Slant * 2); bool wall = string.IsNullOrEmpty(g.BgPath) && !Store.Children(g).Any(x => GameArt.Of(x).tall != null); tallW = wall ? wideW : Math.Min(w, w / n + Slant * 1.6);
        Children.Add(tall = new ArtLayer(v, g, Tint, tallW, h, geo, tallX, false, Fade.Down));
        if (!wall) { Children.Add(wide = new ArtLayer(v, g, Tint, wideW, h, geo, wideX, true, Fade.Down) { Opacity = 0, Ready = () => warm = false }); }
        dim = new Pane(geo, Look.B(night)); dim.Opacity = .2; Children.Add(dim);

        side = new Grid { Children = { Board.Title(g.Label, 30) } }; side.LayoutTransform = new RotateTransform(-90 + Math.Atan(Slant / h) * 180 / Math.PI); side.Opacity = 0; side.IsHitTestVisible = false;
        side.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); side.HorizontalAlignment = HorizontalAlignment.Left; side.VerticalAlignment = VerticalAlignment.Center;
        side.RenderTransform = new TransformGroup { Children = { new TranslateTransform(-side.DesiredSize.Width / 2, 0), mid } }; Children.Add(side); Board.Cache(side);
        foreach (var c in new[] { small, big }) { c.RenderTransform = mid; Children.Add(c); }
        Fill(small, Small, false); Fill(big, Big, true);
        if (i < n - 1) Children.Add(new Shape { Data = new LineGeometry(new(Slant / 2 - 2, 0), new(-Slant / 2 - 2, h)), Stroke = Look.B(Look.Mix(Tint, Colors.White, .25)), StrokeThickness = 3, IsHitTestVisible = false, RenderTransform = edgeX });
        over = new Pane(geo, Look.B(Look.A(Colors.White, .22))); over.Visibility = Visibility.Collapsed; Children.Add(over);
        MouseEnter += (_, _) => view.Hover(this, true); MouseLeave += (_, _) => view.Hover(this, false);
    }

    double X(double y) => Slant * (.5 - y / H);
    /// Titre et icônes suivent l'inclinaison du panneau ; origine horizontale = centre de la section.
    void Fill(Canvas to, List<Tile> list, bool large)
    {
        var cfg = Store.Cfg; var kids = Store.Children(It).ToList(); double share = count == 1 ? 1 : SectionsView.Share, availW = large ? W * share - Slant - 70 : W / count - 24;
        double size = large ? 50 : Math.Min(27, availW / Math.Max(1, It.Label.Length) * 1.42); var head = Board.Head(It, Tint, size, HorizontalAlignment.Center); double hh = head.DesiredSize.Height;
        double top = view.Top + (large ? 34 : 28), bottom = H - view.Bottom, room = bottom - top - hh - 24;
        var p = IconField.Fit(kids.Count, availW, cfg.TitleTop ? room * .82 : Math.Min(room, bottom - H * .34), large ? 84 : 54, large ? 13 : 11, cfg.IconStyle, large, large ? 7 : 4);
        double y0 = cfg.IconAnchor switch { "Haut" when cfg.TitleTop => top + hh + 18, "Centre" => cfg.TitleTop ? top + hh + 12 + (room - p.Height) / 2 : (H - p.Height) / 2, _ => bottom - p.Height };
        for (int k = 0; k < kids.Count; k++)
        {
            var t = IconField.Make(kids[k], p); double y = y0 + p.At[k].Y; Canvas.SetLeft(t, X(y + p.CellH / 2) - p.Width / 2 + p.At[k].X); Canvas.SetTop(t, y); to.Children.Add(t); list.Add(t);
            var item = kids[k]; t.MouseEnter += (_, _) => view.Preview(() => Show(item));
        }
        double hy = cfg.TitleTop ? top : y0 - hh - 14; Canvas.SetLeft(head, X(hy + hh / 2) - head.DesiredSize.Width / 2); Canvas.SetTop(head, hy); Board.Cache(head); to.Children.Add(head);
    }

    /// Place le panneau entre deux abscisses : seuls le contour et le centre changent, donc l'animation reste légère.
    public void Span(double a, double b)
    {
        bool first = index == 0, last = index == count - 1; double g = 2, s = Slant / 2;
        fig.StartPoint = new(first ? 0 : a + s + g, 0); gTr.Point = new(last ? W : b + s - g, 0); gBr.Point = new(last ? W : b - s - g, H); gBl.Point = new(first ? 0 : a - s + g, H);
        edgeX.X = b; mid.X = (a + b) / 2; tallX.X = mid.X - tallW / 2; wideX.X = mid.X - wideW / 2;
    }
    protected override HitTestResult HitTestCore(PointHitTestParameters p) => geo.FillContains(p.HitPoint) ? new PointHitTestResult(this, p.HitPoint) : null;

    // ---------- États ----------
    /// state : 0 repos, 1 ouvert, 2 réduit
    public void State(int state, bool hover, bool animate)
    {
        int ms = animate ? 320 : 1; bool open = state == 1, wasOpen = big.IsHitTestVisible;
        small.IsHitTestVisible = state == 0; big.IsHitTestVisible = open;
        small.BeginAnimation(OpacityProperty, Board.Anim(state == 0 ? 1 : 0, animate ? 180 : 1)); side.BeginAnimation(OpacityProperty, Board.Anim(state == 2 ? 1 : 0, ms, null, animate && state == 2 ? 120 : 0));
        big.BeginAnimation(OpacityProperty, Board.Anim(open ? 1 : 0, animate ? 200 : 1)); wide?.BeginAnimation(OpacityProperty, Board.Anim(open ? 1 : 0, ms));
        Lit(state, hover, ms); if (open && !wasOpen && animate) view.Cascade(Big);
    }
    public void Lit(int state, bool hover, int ms = 200) => dim.BeginAnimation(OpacityProperty, Board.Anim(state == 2 ? hover ? .3 : .58 : hover || state == 1 ? 0 : .2, ms));
    public override bool Target { set => over.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
    public void Show(Item i) { tall.Show(i); wide?.Show(i); }
    public bool Next() { wide?.Next(); return tall.Next(); }
    bool warm;
    public bool Warm() { if (warm) return false; warm = true; if (big.IsHitTestVisible) return false; Board.Prime(big); if (wide != null) Board.Prime(wide); return true; }
}

/// La disposition en sections verticales.
public class SectionsView : Board
{
    public const double Share = .56;
    public readonly List<Section> All = new(); public Section Open; Section hover; int turn; double[] from, to;

    public SectionsView(double w, double h, string openId) : base(w, h)
    {
        var gs = Groups; for (int i = 0; i < gs.Count; i++) { var s = new Section(this, gs[i], i, gs.Count, w, h); All.Add(s); Children.Add(s); }
        Finish(); Open = All.FirstOrDefault(s => s.It.Id == openId); Apply(false); Place();
    }
    protected override IEnumerable<Tile> GroupTiles => All.SelectMany(s => Open == null ? s.Small : s == Open ? s.Big : Enumerable.Empty<Tile>());
    public override string OpenId => Open?.It.Id;
    void Place()
    {
        double sum = All.Sum(s => s.Flex), x = 0;
        foreach (var s in All) { double b = x + W * s.Flex / sum; s.Span(x, b); x = b; }
    }
    void Apply(bool animate)
    {
        from = All.Select(s => s.Flex).ToArray(); to = All.Select(s => Open != s ? 1 : Share / (1 - Share) * Math.Max(1, All.Count - 1)).ToArray();
        for (int i = 0; i < All.Count; i++) { var s = All[i]; SetZIndex(s, s == Open ? 1 : 0); if (!animate) s.Flex = to[i]; s.State(StateOf(s), s == hover, animate); }
        if (animate) Move(t => { for (int i = 0; i < All.Count; i++) All[i].Flex = from[i] + (to[i] - from[i]) * t; Place(); }, 440, Back(Open == null ? .1 : .25));
    }
    int StateOf(Section s) => Open == null ? 0 : s == Open ? 1 : 2;
    public void Hover(Section s, bool on) { if (on) Boost(500); hover = on ? s : hover == s ? null : hover; s.Lit(StateOf(s), s == hover); }
    public override void Click(GroupNode n, Point p) { if (n is not Section s) return; Begin(); Burst(p, s.Tint); Open = Open == s ? null : s; Apply(true); }
    public override bool Collapse() { if (Open == null) return false; Open = null; Apply(true); return true; }
    public override bool Nav(int dx, int dy)
    {
        if (dx == 0 || All.Count == 0) return false; int i = Open == null ? (dx > 0 ? 0 : All.Count - 1) : Math.Clamp(All.IndexOf(Open) + dx, 0, All.Count - 1); if (All[i] == Open) return true;
        Open = All[i]; Apply(true); return true;
    }
    protected override bool Warm() => All.Any(s => s.Warm());
    /// Change l'illustration d'une section à la fois, jamais celle qu'on regarde.
    public override void Rotate()
    {
        if (Busy || Lite) return; Boost(1500);
        for (int k = 0; k < All.Count; k++) { var s = All[turn++ % All.Count]; if (s != hover && s != Open && s.Next()) return; }
    }
}
