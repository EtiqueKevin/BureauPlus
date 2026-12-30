using System.Windows.Media.Media3D;
namespace BureauPlus;

// ==================== Bandes horizontales ====================
public class Band : GroupNode
{
    public const double Slant = 46;
    public double Flex = 1; public readonly List<Tile> Small = new(), Big = new(); public readonly Color Tint;
    readonly BandsView view; readonly double W, H; readonly int index, count;
    readonly TranslateTransform mid = new(), artY = new(), edgeY = new(); readonly Canvas small = new(), big = new() { Opacity = 0, IsHitTestVisible = false };
    readonly ArtLayer art; readonly double artH; readonly Pane dim, over;
    readonly LineSegment gTr = new(), gBr = new(), gBl = new(); readonly PathFigure fig; readonly PathGeometry geo;

    public Band(BandsView v, Item g, int i, int n, double w, double h, double room)
    {
        view = v; It = g; index = i; count = n; W = w; H = h; Width = w; Height = h; Tint = Board.TintOf(g, i);
        fig = new PathFigure(new(), new PathSegment[] { gTr, gBr, gBl }, true); geo = new PathGeometry(new[] { fig }); artH = Math.Min(room, room * (n == 1 ? 1 : BandsView.Share) + Slant * 2) + (i == n - 1 ? 200 : 0);
        Children.Add(art = new ArtLayer(v, g, Tint, w, artH, geo, artY, true, Fade.Left)); dim = new Pane(geo, Look.B(Board.NightOf(Tint))) { Opacity = .25 }; Children.Add(dim);
        foreach (var c in new[] { small, big }) { c.RenderTransform = mid; Children.Add(c); }
        Fill(small, Small, room / n - 16, false); Fill(big, Big, room * (n == 1 ? 1 : BandsView.Share) - Slant * 1.4, true);
        if (i < n - 1) Children.Add(new Shape { Data = new LineGeometry(new(0, Slant / 2 - 1), new(w, -Slant / 2 - 1)), Stroke = Look.B(Look.Mix(Tint, Colors.White, .25)), StrokeThickness = 3, IsHitTestVisible = false, RenderTransform = edgeY });
        over = new Pane(geo, Look.B(Look.A(Colors.White, .22))) { Visibility = Visibility.Collapsed }; Children.Add(over);
        MouseEnter += (_, _) => view.Hover(this, true); MouseLeave += (_, _) => view.Hover(this, false);
    }
    /// Titre à gauche, icônes à droite ; origine verticale = centre de la bande.
    void Fill(Canvas to, List<Tile> list, double h, bool large)
    {
        var kids = Store.Children(It).ToList(); double left = W * (large ? .36 : .3), w = W - left - 40; double y(double x) => Slant * (.5 - x / W);
        double size = large ? 54 : Math.Min(32, h * .26); var head = Board.Head(It, Tint, size, HorizontalAlignment.Left); double hw = Math.Min(head.DesiredSize.Width, left - 90);
        Canvas.SetLeft(head, 56); Canvas.SetTop(head, y(56 + hw / 2) - head.DesiredSize.Height / 2); head.MaxWidth = left - 70; Board.Cache(head); to.Children.Add(head);
        var p = IconField.Fit(kids.Count, w, h, large ? 80 : 50, large ? 13 : 11, large ? Store.Cfg.IconStyle : "Grille", large, 14);
        for (int k = 0; k < kids.Count; k++)
        {
            double x = left + (large ? (w - p.Width) / 2 : w - p.Width) + p.At[k].X; var t = IconField.Make(kids[k], p); Canvas.SetLeft(t, x); Canvas.SetTop(t, y(x + p.CellW / 2) - p.Height / 2 + p.At[k].Y); to.Children.Add(t); list.Add(t);
            var item = kids[k]; t.MouseEnter += (_, _) => view.Preview(() => art.Show(item));
        }
    }
    public void Span(double a, double b)
    {
        bool first = index == 0, last = index == count - 1; double g = 2, s = Slant / 2;
        fig.StartPoint = new(0, first ? 0 : a + s + g); gTr.Point = new(W, first ? 0 : a - s + g); gBr.Point = new(W, last ? H : b - s - g); gBl.Point = new(0, last ? H : b + s - g);
        edgeY.Y = b; mid.Y = (a + b) / 2; artY.Y = mid.Y - artH / 2;
    }
    protected override HitTestResult HitTestCore(PointHitTestParameters p) => geo.FillContains(p.HitPoint) ? new PointHitTestResult(this, p.HitPoint) : null;
    public void State(int state, bool hover, bool animate)
    {
        bool open = state == 1, was = big.IsHitTestVisible; small.IsHitTestVisible = state == 0; big.IsHitTestVisible = open; int ms = animate ? 200 : 1;
        small.BeginAnimation(OpacityProperty, Board.Anim(open ? 0 : state == 2 ? .0 : 1, ms)); big.BeginAnimation(OpacityProperty, Board.Anim(open ? 1 : 0, ms)); Lit(state, hover, ms); mini?.BeginAnimation(OpacityProperty, Board.Anim(state == 2 ? 1 : 0, ms));
        if (state == 2 && mini == null) { mini = new Grid { Children = { Board.Title(It.Label, 20) }, IsHitTestVisible = false, RenderTransform = mid }; mini.Measure(new Size(W, H)); var c = new Canvas { IsHitTestVisible = false }; Canvas.SetLeft(mini, 56); Canvas.SetTop(mini, Slant * .45 - mini.DesiredSize.Height / 2); c.Children.Add(mini); Board.Cache(mini); Children.Add(c); }
        if (open && !was && animate) view.Cascade(Big, 90);
    }
    Grid mini;
    public void Lit(int state, bool hover, int ms = 200) => dim.BeginAnimation(OpacityProperty, Board.Anim(state == 2 ? hover ? .25 : .55 : hover || state == 1 ? 0 : .25, ms));
    public override bool Target { set => over.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
    public bool Next() => art.Next();
    bool warm; public bool Warm() { if (warm) return false; warm = true; if (big.IsHitTestVisible) return false; Board.Prime(big); return true; }
}

public class BandsView : Board
{
    public const double Share = .56; public readonly List<Band> All = new(); public Band Open; Band hover; int turn; double[] from, to;
    public BandsView(double w, double h, string openId) : base(w, h)
    {
        var gs = Groups; double area = Store.Cfg.DockTop ? h : h - Bottom + 14;   // la dernière bande descend derrière la barre
        for (int i = 0; i < gs.Count; i++) { var s = new Band(this, gs[i], i, gs.Count, w, h, area - Top); All.Add(s); Children.Add(s); }
        if (gs.Count > 0) Background = Look.B(NightOf(TintOf(gs[^1], gs.Count - 1))); area_ = area; Finish(); Open = All.FirstOrDefault(s => s.It.Id == openId); Apply(false); Place();
    }
    readonly double area_;
    protected override IEnumerable<Tile> GroupTiles => All.SelectMany(s => Open == null ? s.Small : s == Open ? s.Big : Enumerable.Empty<Tile>());
    public override string OpenId => Open?.It.Id;
    void Place() { double sum = All.Sum(s => s.Flex), y = Top, h = area_ - Top; foreach (var s in All) { double b = y + h * s.Flex / sum; s.Span(y, b); y = b; } }
    int StateOf(Band s) => Open == null ? 0 : s == Open ? 1 : 2;
    void Apply(bool animate)
    {
        from = All.Select(s => s.Flex).ToArray(); to = All.Select(s => Open != s ? 1 : Share / (1 - Share) * Math.Max(1, All.Count - 1)).ToArray();
        for (int i = 0; i < All.Count; i++) { if (!animate) All[i].Flex = to[i]; All[i].State(StateOf(All[i]), All[i] == hover, animate); }
        if (animate) Move(t => { for (int i = 0; i < All.Count; i++) All[i].Flex = from[i] + (to[i] - from[i]) * t; Place(); }, 440, Back(Open == null ? .1 : .2));
    }
    public void Hover(Band s, bool on) { if (on) Boost(500); hover = on ? s : hover == s ? null : hover; s.Lit(StateOf(s), s == hover); }
    public override void Click(GroupNode n, Point p) { if (n is not Band s) return; Begin(); Burst(p, s.Tint); Open = Open == s ? null : s; Apply(true); }
    public override bool Collapse() { if (Open == null) return false; Open = null; Apply(true); return true; }
    public override bool Nav(int dx, int dy)
    {
        int d = dy != 0 ? dy : dx; if (d == 0 || All.Count == 0) return false; int i = Open == null ? (d > 0 ? 0 : All.Count - 1) : Math.Clamp(All.IndexOf(Open) + d, 0, All.Count - 1); if (All[i] != Open) { Open = All[i]; Apply(true); } return true;
    }
    protected override bool Warm() => All.Any(s => s.Warm());
    public override void Rotate() { if (Busy || Lite) return; for (int k = 0; k < All.Count; k++) { var s = All[turn++ % All.Count]; if (s != hover && s != Open && s.Next()) return; } }
}

// ==================== Carrousel 3D ====================
/// Zone cliquable qui suit une carte 3D à l'écran.
public class Spot : GroupNode
{
    readonly Rectangle over = new() { RadiusX = 18, RadiusY = 18, StrokeThickness = 4, Visibility = Visibility.Collapsed, IsHitTestVisible = false }; public readonly TranslateTransform Pos = new(); public int Index;
    public Spot(Item g, int i) { It = g; Index = i; Background = Brushes.Transparent; over.Stroke = Look.B(Store.T.Accent); over.Fill = Look.B(Look.A(Colors.White, .18)); Children.Add(over); RenderTransform = Pos; Cursor = Cursors.Hand; }
    public override bool Target { set => over.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
}

public class CarouselView : Board
{
    const double CardW = 330, CardH = 460, Mirror = 120, Eye = 2.72, Fov = 34, Lift = .1;
    class Card { public Item G; public Color Tint; public GeometryModel3D Model; public readonly TranslateTransform3D Pos = new(); public readonly AxisAngleRotation3D Rot = new(new Vector3D(0, 1, 0), 0); public ImageBrush Face = new(); public List<Item> Arts; public int Art = -1; public Canvas Panel; public List<Tile> Tiles = new(); public Spot Spot; public int Load; public List<BitmapSource> Wall; }
    readonly List<Card> cards = new(); readonly Model3DGroup scene = new(); readonly Viewport3D port; readonly Canvas spots = new(), panels = new(), backs = new() { IsHitTestVisible = false }; readonly double stageH, stageY; int focus; double pos, posFrom; int order = -1; bool warm;

    public CarouselView(double w, double h, string openId) : base(w, h)
    {
        var gs = Groups; double usable = h - Top - Bottom; stageY = Top + 8; stageH = usable * .7; focus = Math.Max(0, gs.FindIndex(g => g.Id == openId)); if (openId == null && gs.Count > 2) focus = gs.Count / 2 - (gs.Count % 2 == 0 ? 1 : 0); pos = focus;
        Children.Add(backs); port = new Viewport3D { Width = w, Height = stageH, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, stageY, 0, 0), ClipToBounds = false, IsHitTestVisible = false, Camera = new PerspectiveCamera(new(0, 0, Eye), new(0, 0, -1), new(0, 1, 0), 2 * Math.Atan(Math.Tan(Fov * Math.PI / 360) * w / stageH) * 180 / Math.PI) };
        scene.Children.Add(new AmbientLight(Colors.White)); port.Children.Add(new ModelVisual3D { Content = scene }); Children.Add(port); Children.Add(spots); Children.Add(panels);
        // Une carte = deux triangles : quasiment gratuit pour la carte graphique.
        double cw = 1.0, ch = CardH / CardW, mh = Mirror / CardW; var mesh = new MeshGeometry3D { Positions = { new(-cw / 2, ch / 2, 0), new(cw / 2, ch / 2, 0), new(cw / 2, -ch / 2 - mh, 0), new(-cw / 2, -ch / 2 - mh, 0) }, TextureCoordinates = { new(0, 0), new(1, 0), new(1, 1), new(0, 1) }, TriangleIndices = { 0, 3, 2, 0, 2, 1 } }; mesh.Freeze();
        for (int i = 0; i < gs.Count; i++)
        {
            var g = gs[i]; var c = new Card { G = g, Tint = TintOf(g, i), Arts = Store.Children(g).Where(x => GameArt.Of(x).tall != null).ToList(), Spot = new Spot(g, i) };
            var tr = new Transform3DGroup(); tr.Children.Add(new RotateTransform3D(c.Rot)); tr.Children.Add(c.Pos);
            c.Model = new GeometryModel3D(mesh, new DiffuseMaterial(c.Face)) { Transform = tr }; c.Model.BackMaterial = c.Model.Material; cards.Add(c); spots.Children.Add(c.Spot); Load(c);
            c.Panel = Fill(c); panels.Children.Add(c.Panel);
        }
        Finish(); Place(); Show(false);
    }
    /// Dessine la carte (affiche, titre, bords arrondis, reflet) dans une seule texture.
    void Load(Card c)
    {
        int id = ++c.Load; double z = Math.Min(1.5, VisualTreeHelper.GetDpi(Desk.I).DpiScaleX * 1.1); var g = c.G; string path = !string.IsNullOrEmpty(g.BgPath) ? g.BgPath : c.Arts.Count > 0 ? GameArt.Of(c.Arts[c.Art = (c.Art + 1) % c.Arts.Count]).tall : null; string name = g.Label.ToUpperInvariant(), sub = Count(g); var tint = c.Tint;
        void Draw(List<BitmapSource> wall) => ArtLayer.Paint(this, () =>
        {
            if (id != c.Load) return null; var face = ArtLayer.Compose(path == null ? null : ArtLayer.Decode(path, (int)(CardH * z)), wall, CardW, CardH, z, tint, NightOf(tint), Fade.Card);
            var v = new DrawingVisual(); using (var dc = v.RenderOpen())
            {
                var r = new Rect(1, 1, CardW - 2, CardH - 2); var br = new ImageBrush(face) { Stretch = Stretch.Fill }; dc.DrawRoundedRectangle(br, new Pen(new SolidColorBrush(Look.A(Look.Mix(tint, Colors.White, .45), .9)), 2), r, 20, 20);
                FormattedText F(string s, double size, FontWeight fw, double op) => new(s, new System.Globalization.CultureInfo("fr-FR"), FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI Variable Display"), FontStyles.Normal, fw, FontStretches.Normal), size, new SolidColorBrush(Color.FromArgb((byte)(op * 255), 255, 255, 255)), z) { MaxTextWidth = CardW - 40, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
                dc.DrawText(F(name, 30, FontWeights.Black, 1), new(20, 18)); dc.DrawRoundedRectangle(new SolidColorBrush(tint), null, new Rect(20, 62, 46, 4), 2, 2); dc.DrawText(F(sub, 14, FontWeights.Normal, .85), new(20, 74));
                // reflet
                dc.PushTransform(new MatrixTransform(1, 0, 0, -1, 0, CardH * 2 + 8)); dc.PushOpacityMask(new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(110, 0, 0, 0), 90) { MappingMode = BrushMappingMode.Absolute, StartPoint = new(0, CardH - Mirror + 16), EndPoint = new(0, CardH) }); dc.DrawRoundedRectangle(br, null, r, 20, 20); dc.Pop(); dc.Pop();
            }
            v.Clip = new RectangleGeometry(new Rect(0, 0, CardW, CardH + Mirror)); return ArtLayer.Render(v, CardW, CardH + Mirror, z, true);
        }, b => { if (id == c.Load) { c.Face.ImageSource = b; warm = false; Settle(); } });
        if (path != null) Draw(null); else if (c.Wall != null) Draw(c.Wall); else { Draw(null); ArtLayer.WallOf(g, l => { c.Wall = l; id = ++c.Load; Draw(l); }); }
    }
    Canvas Fill(Card c)
    {
        var to = new Canvas { Opacity = 0, IsHitTestVisible = false }; var kids = Store.Children(c.G).ToList(); double y0 = stageY + stageH - 18, room = H - Bottom - y0 - 4;
        var p = IconField.Fit(kids.Count, W * .86, room, 58, 12, Store.Cfg.IconStyle, false, 14);
        for (int k = 0; k < kids.Count; k++) { var t = IconField.Make(kids[k], p); Canvas.SetLeft(t, (W - p.Width) / 2 + p.At[k].X); Canvas.SetTop(t, y0 + (room - p.Height) / 2 + p.At[k].Y); to.Children.Add(t); c.Tiles.Add(t); }
        return to;
    }
    /// Écart entre une carte et le centre ; à partir de cinq groupes, le carrousel boucle.
    bool Loop => cards.Count >= 5;
    double Gap(int i) { double d = i - pos, n = cards.Count; return Loop ? d - n * Math.Floor(d / n + .5) : d; }
    void Place()
    {
        double f = H <= 0 ? 1 : stageH / 2 / Math.Tan(Fov * Math.PI / 360);
        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i]; double d = Gap(i), a = Math.Min(1, Math.Abs(d)), b = Math.Max(0, Math.Abs(d) - 1); int s = Math.Sign(d);
            double x = s * (a * 1.12 + b * .62), z = -a * .75 - b * .22, rot = -s * a * 48; c.Pos.OffsetX = x; c.Pos.OffsetZ = z; c.Pos.OffsetY = Lift; c.Rot.Angle = rot; if (Loop) c.Face.Opacity = Math.Clamp(.4 + (cards.Count / 2.0 - Math.Abs(d)) * 1.2, 0, 1);
            // même calcul à plat, pour la zone cliquable
            double r = rot * Math.PI / 180, x1 = x - .5 * Math.Cos(r), z1 = z + .5 * Math.Sin(r), x2 = x + .5 * Math.Cos(r), z2 = z - .5 * Math.Sin(r), px1 = W / 2 + x1 * f / (Eye - z1), px2 = W / 2 + x2 * f / (Eye - z2), k = f / (Eye - z), half = CardH / CardW / 2 * k;
            c.Spot.Pos.X = Math.Min(px1, px2); c.Spot.Pos.Y = stageY + stageH / 2 - Lift * k - half; double sw = Math.Max(8, Math.Abs(px2 - px1)), sh = half * 2; if (!Busy || Math.Abs(c.Spot.Width - sw) > 40 || double.IsNaN(c.Spot.Width)) { c.Spot.Width = sw; c.Spot.Height = sh; }
        }
        int near = (int)Math.Round(pos); if (near == order) return; order = near;   // de la plus lointaine à la plus proche, pour la transparence
        foreach (var c in cards) scene.Children.Remove(c.Model); foreach (var c in cards.OrderByDescending(c => Math.Abs(Gap(cards.IndexOf(c))))) { scene.Children.Add(c.Model); SetZIndex(c.Spot, 100 - (int)Math.Round(Math.Abs(Gap(cards.IndexOf(c))) * 4)); }
    }
    void Show(bool animate)
    {
        for (int i = 0; i < cards.Count; i++) { var c = cards[i]; bool on = i == focus; c.Panel.IsHitTestVisible = on; c.Panel.BeginAnimation(OpacityProperty, Anim(on ? 1 : 0, animate ? on ? 260 : 120 : 1, null, on && animate ? 120 : 0)); }
        if (cards.Count == 0) return; if (animate) Cascade(cards[focus].Tiles, 120);
        var cf = cards[focus]; var b = new ArtLayer(this, cf.G, cf.Tint, W, H, new RectangleGeometry(new Rect(0, 0, W, H)), null, true, Fade.Blur); After(b, backs.Children, backs.Children.Cast<UIElement>().ToList()); backs.Children.Add(b);
    }
    void Go(int i)
    {
        int n = cards.Count; if (n == 0) return; i = Loop ? (i % n + n) % n : Math.Clamp(i, 0, n - 1); if (i == focus) return; double to = Loop ? i + n * Math.Round((pos - i) / n) : i; focus = i; posFrom = pos;
        Move(t => { pos = posFrom + (to - posFrom) * t; Place(); }, 520, Back(.12)); Show(true);
    }
    protected override IEnumerable<Tile> GroupTiles => cards.Count == 0 ? Enumerable.Empty<Tile>() : cards[focus].Tiles;
    public IEnumerable<Tile> Every => cards.SelectMany(c => c.Tiles);
    public override string OpenId => cards.Count == 0 ? null : cards[focus].G.Id;
    public override void Click(GroupNode n, Point p) { if (n is not Spot s) return; Begin(); Burst(p, cards[s.Index].Tint, .8); if (s.Index != focus) Go(s.Index); else { Cascade(cards[focus].Tiles, 0); if (cards[focus].Arts.Count > 1) Load(cards[focus]); } }
    public override bool Nav(int dx, int dy) { int d = dx != 0 ? dx : dy; if (d == 0) return false; Go(focus + d); return true; }
    protected override bool Warm() { if (warm) return false; warm = true; foreach (var c in cards.Where((_, i) => i != focus)) Prime(c.Panel); return true; }
    public override void Rotate() { if (Busy || Lite || cards.Count == 0) return; for (int k = 0; k < cards.Count; k++) { var c = cards[turn++ % cards.Count]; if (cards.IndexOf(c) != focus && c.Arts.Count > 1 && string.IsNullOrEmpty(c.G.BgPath)) { Load(c); return; } } }
    int turn;
}

// ==================== Console ====================
/// Onglet d'un groupe en haut de l'écran.
public class Tab : GroupNode
{
    readonly Border bar, over; readonly TextBlock name; public readonly Color Tint;
    public Tab(Item g, Color tint)
    {
        It = g; Tint = tint; Background = Brushes.Transparent; Cursor = Cursors.Hand; name = Board.Title(g.Label, 19); name.Margin = new(18, 10, 18, 12); Children.Add(name);
        bar = new Border { Height = 4, CornerRadius = new(2), Background = Look.B(tint), VerticalAlignment = VerticalAlignment.Bottom, Margin = new(18, 0, 18, 0), RenderTransformOrigin = new(.5, .5), RenderTransform = new ScaleTransform(0, 1) }; Children.Add(bar);
        over = new Border { CornerRadius = new(10), Background = Look.B("#50FFFFFF"), Visibility = Visibility.Collapsed, IsHitTestVisible = false }; Children.Add(over);
        MouseEnter += (_, _) => { if (!on) name.BeginAnimation(OpacityProperty, Board.Anim(.9, 120)); }; MouseLeave += (_, _) => { if (!on) name.BeginAnimation(OpacityProperty, Board.Anim(.5, 160)); }; Board.Cache(this);
    }
    bool on; public bool Selected { set { on = value; name.BeginAnimation(OpacityProperty, Board.Anim(value ? 1 : .5, 180)); ((ScaleTransform)bar.RenderTransform).BeginAnimation(ScaleTransform.ScaleXProperty, Board.Anim(value ? 1 : 0, 260)); } }
    public override bool Target { set => over.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
}
/// Fond entier : déposer une icône dessus la range dans le groupe affiché.
public class Stage : GroupNode { public Stage() => Background = Brushes.Transparent; public override bool Target { set { } } }

/// Icône présentée comme une jaquette.
public class Cover : Tile
{
    public Cover(Item it, double w, double h, Color tint) : base(it, false, w, h + 34, 54)
    {
        var art = GameArt.Of(it).tall; var box = new Grid { Width = w - 14, Height = h, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        var plate = new Border { CornerRadius = new(14), Background = Look.Grad(Look.Mix(tint, Color.FromRgb(20, 18, 34), .35), Look.Mix(tint, Color.FromRgb(12, 11, 20), .8), 70), BorderBrush = Look.B("#40FFFFFF"), BorderThickness = new(1.5) }; box.Children.Add(plate);
        if (art != null) { int ph = (int)(h * VisualTreeHelper.GetDpi(Desk.I).DpiScaleX * 1.12); System.Threading.Tasks.Task.Run(() => ArtLayer.Decode(art, ph)).ContinueWith(x => { if (x.Result != null) Dispatcher.BeginInvoke(() => { plate.Background = new ImageBrush(x.Result) { Stretch = Stretch.UniformToFill }; Art.Opacity = 0; }); }); }
        else Art.Margin = new(0, (h - Art.Height) / 2, 0, 0);
        Children.Insert(0, box); Label.Margin = new(4, h + 8, 4, 0); Label.Visibility = Visibility.Visible; Label.Opacity = 1; Label.Effect = null; Label.Foreground = Brushes.White; Label.FontSize = 12.5; Label.MaxHeight = 20;
        RenderTransformOrigin = new(.5, .8); RenderTransform = new TranslateTransform(); Board.Cache(this, 1.1);
    }
}

public class ConsoleView : Board
{
    readonly List<Tab> tabs = new(); readonly List<Item> gs; readonly Stage stage = new(); readonly StackPanel strip = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
    readonly Canvas rowHost = new(); readonly TextBlock game, info; readonly double ch, cw, rowY; ArtLayer hero; List<Cover> tiles = new(); Canvas row; readonly TranslateTransform scroll = new(); double scrollTo; int group; Item shown;
    public ConsoleView(double w, double h, string openId) : base(w, h)
    {
        gs = Groups; ch = Math.Clamp((h - Top - Bottom) * .27, 130, 270); cw = ch * .69 + 14; rowY = h - Bottom - ch - 44; Children.Add(stage);
        for (int i = 0; i < gs.Count; i++) { var t = new Tab(gs[i], TintOf(gs[i], i)); tabs.Add(t); strip.Children.Add(t); }
        strip.Margin = new(0, Top + 18, 0, 0); var vb = new Viewbox { Child = strip, StretchDirection = StretchDirection.DownOnly, MaxWidth = w - 40, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center }; Children.Add(vb);
        game = Title("", 50); info = Text("", 15, FontWeights.Normal, .8); var s = new StackPanel { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, Margin = new(58, rowY - 118, 0, 0), IsHitTestVisible = false, MaxWidth = w * .8, Children = { game, info } }; Children.Add(s);
        rowHost.RenderTransform = scroll; Children.Add(rowHost); Finish(); group = Math.Max(0, gs.FindIndex(g => g.Id == openId)); if (gs.Count > 0) Open(false, 1);
    }
    void Open(bool animate, int dir)
    {
        var g = gs[group]; var tint = tabs[group].Tint; for (int i = 0; i < tabs.Count; i++) tabs[i].Selected = i == group; stage.It = g;
        var old = row; row = new Canvas(); tiles = new(); double x = 50; foreach (var k in Store.Children(g)) { var t = new Cover(k, cw, ch, tint); Canvas.SetLeft(t, x); Canvas.SetTop(t, rowY); x += cw + 4; row.Children.Add(t); tiles.Add(t); var it = k; t.MouseEnter += (_, _) => { Lift(t, true); Preview(() => Focus(it)); }; t.MouseLeave += (_, _) => Lift(t, false); }
        rowHost.Children.Add(row); scrollTo = 0; scroll.BeginAnimation(TranslateTransform.XProperty, null); scroll.X = 0;
        if (old != null) Leave(rowHost, old);
        if (animate) { Begin(); var m = new TranslateTransform(dir * 160, 0); row.RenderTransform = m; m.BeginAnimation(TranslateTransform.XProperty, Anim(0, 420, Back(.15))); row.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260))); }
        var prev = hero; hero = new ArtLayer(this, g, tint, W, H, new RectangleGeometry(new Rect(0, 0, W, H)), null, true, Fade.Hero); Children.Insert(0, hero);
        if (prev != null) { SetZIndex(prev, -1); After(hero, Children, new() { prev }); } prev = null; old = null;
        shown = null; game.Text = g.Label.ToUpperInvariant(); info.Text = Count(g) + "   ·   clique pour lancer, molette ou flèches pour défiler"; Settle();
    }
    static void Leave(Canvas host, Canvas old) { old.IsHitTestVisible = false; var a = Anim(0, 140); a.Completed += (_, _) => { host.Children.Remove(old); old.Children.Clear(); }; old.BeginAnimation(OpacityProperty, a); }
    static void Lift(Cover t, bool on)
    {
        if (t.RenderTransform is not TranslateTransform m) return; m.BeginAnimation(TranslateTransform.YProperty, Anim(on ? -12 : 0, 180));
    }
    void Focus(Item i) { if (shown == i || Busy) return; shown = i; hero.Show(i); game.Text = i.Label.ToUpperInvariant(); info.Text = Steam.Info(i) ?? gs[group].Label; }
    protected override IEnumerable<Tile> GroupTiles => tiles;
    public override string OpenId => gs.Count == 0 ? null : gs[group].Id;
    public override void Click(GroupNode n, Point p) { if (n is Tab t) { int i = tabs.IndexOf(t); if (i == group) return; Begin(); Burst(p, t.Tint, .8); int d = Math.Sign(i - group); group = i; Open(true, d); } }
    public override bool Nav(int dx, int dy)
    {
        if (dx != 0) { int i = Math.Clamp(group + dx, 0, gs.Count - 1); if (i != group) { group = i; Open(true, dx); } return true; }
        double min = Math.Min(0, W - 100 - tiles.Count * (cw + 4)); scrollTo = Math.Clamp(scrollTo - dy * (cw + 4) * 2, min, 0); Boost(500); scroll.BeginAnimation(TranslateTransform.XProperty, Anim(scrollTo, 320)); return true;
    }
    public override void Rotate() { if (!Busy && !Lite && shown == null) hero?.Next(); }
}

// ==================== Mosaïque ====================
public class Mosaic : GroupNode
{
    public readonly List<Tile> Tiles = new(); public readonly Color Tint; public Rect Cell; readonly ArtLayer art; readonly Rectangle over, dim; readonly ScaleTransform zoom = new(1, 1);
    public Mosaic(MosaicView v, Item g, Color tint, Rect cell, bool big)
    {
        It = g; Tint = tint; Cell = cell; Width = cell.Width; Height = cell.Height; HorizontalAlignment = HorizontalAlignment.Left; VerticalAlignment = VerticalAlignment.Top; Margin = new(cell.X, cell.Y, 0, 0); Background = Brushes.Transparent; Cursor = big ? null : Cursors.Hand;
        double r = 22, w = cell.Width, h = cell.Height; var shape = new RectangleGeometry(new Rect(0, 0, w, h), r, r); Children.Add(art = new ArtLayer(v, g, tint, w, h, shape, null, w > h * .9, Fade.Card));
        dim = new Rectangle { RadiusX = r, RadiusY = r, Fill = Look.B(Board.NightOf(tint)), Opacity = big ? 0 : .22, IsHitTestVisible = false }; Children.Add(dim); Children.Add(new Rectangle { RadiusX = r, RadiusY = r, Stroke = Look.B(Look.A(Look.Mix(tint, Colors.White, .5), .55)), StrokeThickness = 1.5, IsHitTestVisible = false });
        var head = Board.Head(g, tint, big ? 48 : Math.Clamp(w / 13, 20, 32), HorizontalAlignment.Left); head.Margin = new(big ? 36 : 22, big ? 28 : 16, 16, 0); head.VerticalAlignment = VerticalAlignment.Top; head.HorizontalAlignment = HorizontalAlignment.Left; Board.Cache(head); Children.Add(head);
        var kids = Store.Children(g).ToList(); var c = new Canvas(); Children.Add(c); double top = head.DesiredSize.Height + (big ? 28 : 16) + 10, room = h - top - (big ? 26 : 14), pw = w - (big ? 72 : 36);
        var p = IconField.Fit(kids.Count, pw, big ? room * .9 : room * .72, big ? 88 : 50, big ? 13 : 11, big ? Store.Cfg.IconStyle : "Grille", big, 12, !big);
        for (int k = 0; k < kids.Count; k++) { var t = IconField.Make(kids[k], p); Canvas.SetLeft(t, (big ? (w - p.Width) / 2 : 18) + p.At[k].X); Canvas.SetTop(t, h - (big ? 26 : 14) - p.Height + p.At[k].Y); c.Children.Add(t); Tiles.Add(t); var it = kids[k]; t.MouseEnter += (_, _) => v.Preview(() => art.Show(it)); }
        over = new Rectangle { RadiusX = r, RadiusY = r, Fill = Look.B("#38FFFFFF"), Visibility = Visibility.Collapsed, IsHitTestVisible = false }; Children.Add(over);
        if (big) return; RenderTransformOrigin = new(.5, .5); RenderTransform = zoom;
        MouseEnter += (_, _) => { Board.Boost(500); Panel.SetZIndex(this, 2); Grow(1.018); dim.BeginAnimation(OpacityProperty, Board.Anim(0, 180)); }; MouseLeave += (_, _) => { Panel.SetZIndex(this, 0); Grow(1); dim.BeginAnimation(OpacityProperty, Board.Anim(.22, 220)); };
    }
    void Grow(double k) { zoom.BeginAnimation(ScaleTransform.ScaleXProperty, Board.Anim(k, 200)); zoom.BeginAnimation(ScaleTransform.ScaleYProperty, Board.Anim(k, 200)); }
    public override bool Target { set => over.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
    public bool Next() => art.Next();
}

public class MosaicView : Board
{
    readonly List<Mosaic> all = new(); Mosaic open; readonly Stage shade = new() { Background = Look.B("#0B0A12"), Opacity = 0, IsHitTestVisible = false }; int turn;
    public MosaicView(double w, double h, string openId) : base(w, h)
    {
        var gs = Groups; double m = 16, x0 = m, y0 = Top + m, aw = w - m * 2, ah = h - Top - Bottom - m; int rows = gs.Count <= 2 ? 1 : gs.Count <= 7 ? 2 : 3; var lines = new List<List<int>>();
        for (int r = 0, k = 0; r < rows; r++) { int n = (gs.Count - k) / (rows - r); lines.Add(Enumerable.Range(k, n).ToList()); k += n; }   // rangées de largeurs inégales, selon le nombre d'icônes
        double rh = (ah - m * (rows - 1)) / rows;
        for (int r = 0; r < rows; r++)
        {
            var wt = lines[r].Select(i => Math.Sqrt(Store.Children(gs[i]).Count() + 3)).ToList(); double sum = wt.Sum(), x = x0, free = aw - m * (lines[r].Count - 1);
            for (int c = 0; c < lines[r].Count; c++) { int i = lines[r][c]; double cwid = free * wt[c] / sum; var a = new Mosaic(this, gs[i], TintOf(gs[i], i), new Rect(x, y0 + r * (rh + m), cwid, rh), false); x += cwid + m; all.Add(a); Children.Add(a); }
        }
        Children.Add(shade); SetZIndex(shade, 10); Finish(); var o = all.FirstOrDefault(a => a.It.Id == openId); if (o != null) Expand(o, false);
    }
    void Expand(Mosaic a, bool animate)
    {
        var full = new Rect(34, Top + 26, W - 68, H - Top - Bottom - 40); open = new Mosaic(this, a.It, a.Tint, full, true); SetZIndex(open, 20); Children.Add(open); shade.IsHitTestVisible = true;
        shade.BeginAnimation(OpacityProperty, Anim(.78, animate ? 260 : 1)); if (!animate) return;
        // La tuile grandit depuis sa case jusqu'au plein écran.
        var s = new ScaleTransform(a.Cell.Width / full.Width, a.Cell.Height / full.Height); var t = new TranslateTransform(a.Cell.X - full.X, a.Cell.Y - full.Y); open.RenderTransform = new TransformGroup { Children = { s, t } }; double sx = s.ScaleX, sy = s.ScaleY, tx = t.X, ty = t.Y;
        Move(k => { s.ScaleX = sx + (1 - sx) * k; s.ScaleY = sy + (1 - sy) * k; t.X = tx * (1 - k); t.Y = ty * (1 - k); }, 400, Back(.12)); open.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120))); Cascade(open.Tiles, 160);
    }
    protected override IEnumerable<Tile> GroupTiles => open != null ? open.Tiles : all.SelectMany(a => a.Tiles);
    public override string OpenId => open?.It.Id;
    public override void Click(GroupNode n, Point p) { if (open != null) { Collapse(); return; } if (n is not Mosaic a) return; Begin(); Expand(a, true); Burst(p, a.Tint); }
    public override bool Collapse()
    {
        if (open == null) return false; var o = open; open = null; Begin(); shade.IsHitTestVisible = false; shade.BeginAnimation(OpacityProperty, Anim(0, 220)); o.IsHitTestVisible = false;
        o.RenderTransformOrigin = new(.5, .5); var s = new ScaleTransform(1, 1); o.RenderTransform = s; foreach (var d in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) s.BeginAnimation(d, Anim(.9, 200)); var f = Anim(0, 180); f.Completed += (_, _) => Children.Remove(o); o.BeginAnimation(OpacityProperty, f); return true;
    }
    public override bool Nav(int dx, int dy)
    {
        if (open == null || dx == 0) return false; int i = Math.Clamp(all.FindIndex(a => a.It.Id == open.It.Id) + dx, 0, all.Count - 1); if (all[i].It.Id == open.It.Id) return true; Children.Remove(open); open = null; Expand(all[i], true); return true;
    }
    public override void Rotate() { if (Busy || Lite || open != null) return; for (int k = 0; k < all.Count; k++) { var a = all[turn++ % all.Count]; if (!a.IsMouseOver && a.Next()) return; } }
}
