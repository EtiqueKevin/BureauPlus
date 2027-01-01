namespace BureauPlus;

/// Surface "verre" dont le flou doit suivre la position à l'écran.
public class GlassRef { public Shape Surface; public Point Offset; public Size Size; }

/// Rendu : couleurs, formes, icônes stylées et fond d'écran.
public static class Look
{
    public static readonly FontFamily Glyphs = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    public static BitmapSource GlassBmp { get => Desk.I?.GlassBmp; set => Desk.I.GlassBmp = value; }     // fond flouté (petit)
    public static Size GlassSize { get => Desk.I?.Glass ?? default; set => Desk.I.Glass = value; }            // taille de l'écran en DIP

    public static Color C(string s, string fallback = "#808080")
    {
        try { return (Color)ColorConverter.ConvertFromString(s); } catch { return (Color)ColorConverter.ConvertFromString(fallback); }
    }
    public static Color A(Color c, double a) => Color.FromArgb((byte)(Math.Clamp(a, 0, 1) * 255), c.R, c.G, c.B);
    public static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    public static string Hex(Color c) => c.A == 255 ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
    public static SolidColorBrush B(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    public static SolidColorBrush B(string c) => B(C(c));
    public static Brush Grad(Color a, Color b, double angle = 60) { var g = new LinearGradientBrush(a, b, angle); g.Freeze(); return g; }

    public static Geometry ShapeGeo(string shape, double w, double h)
    {
        double m = Math.Min(w, h);
        if (shape == "Squircle" && Math.Abs(w - h) < 1)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                var pts = new List<Point>();
                for (int i = 0; i < 72; i++)
                {
                    double t = i * Math.PI / 36, x = Math.Cos(t), y = Math.Sin(t);
                    pts.Add(new(w / 2 * (1 + Math.Sign(x) * Math.Pow(Math.Abs(x), .44)), h / 2 * (1 + Math.Sign(y) * Math.Pow(Math.Abs(y), .44))));
                }
                c.BeginFigure(pts[0], true, true); c.PolyLineTo(pts.Skip(1).ToList(), true, true);
            }
            g.Freeze(); return g;
        }
        if (shape == "Hexagone")
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new(w / 2, 0), true, true);
                c.PolyLineTo(new[] { new Point(w * .95, h * .25), new(w * .95, h * .75), new(w / 2, h), new(w * .05, h * .75), new(w * .05, h * .25) }, true, true);
            }
            g.Freeze(); return g;
        }
        double r = shape switch { "Carré" => 0, "Cercle" => m / 2, "Arrondi" => m * .2, _ => m * .26 };
        return new RectangleGeometry(new Rect(0, 0, w, h), r, r);
    }

    public static void PlaceGlass(GlassRef g, Point p)
    {
        if (GlassBmp == null || GlassSize.Width < 1) return;
        g.Surface.Fill = new ImageBrush(GlassBmp)
        {
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox, Stretch = Stretch.Fill,
            Viewbox = new Rect((p.X + g.Offset.X) / GlassSize.Width, (p.Y + g.Offset.Y) / GlassSize.Height, g.Size.Width / GlassSize.Width, g.Size.Height / GlassSize.Height)
        };
    }

    static Shape P(Geometry g, Brush fill, Brush stroke = null, double th = 0) =>
        new() { Data = g, Fill = fill, Stroke = stroke, StrokeThickness = th, IsHitTestVisible = false };

    /// L'icône complète (plaque + image + effets) d'un élément, dans un carré de côté s.
    public static FrameworkElement Art(Item it, double s, Theme t, List<GlassRef> glass = null, bool mini = false)
    {
        var root = new Grid { Width = s, Height = s, SnapsToDevicePixels = true };
        bool folder = it.IsGroup, custom = !string.IsNullOrEmpty(it.IconPath), symbol = !string.IsNullOrEmpty(it.Symbol) && !custom;
        bool hasPlate = folder || symbol || (t.Plate != "Aucune" && !(mini && t.Plate == "Verre")) || !string.IsNullOrEmpty(it.Color);
        var geo = ShapeGeo(t.Shape, s, s);
        Shape plate = null;
        if (hasPlate && !(custom && t.Plate == "Aucune"))
        {
            bool blur = glass != null && (folder ? t.GroupGlass : t.Plate == "Verre");
            if (blur)
            {
                var back = P(geo, Brushes.Transparent); root.Children.Add(back);
                glass.Add(new GlassRef { Surface = back, Size = new(s, s) });
            }
            plate = P(geo, PlateBrush(it, t, Colors.SlateGray));
            if (t.Outline > 0) { plate.Stroke = B(t.OutlineColor); plate.StrokeThickness = mini ? Math.Min(.6, t.Outline) : t.Outline; }
            root.Children.Add(plate);
        }

        if (folder && !custom && !symbol) root.Children.Add(Mini(it, s, t));
        else if (symbol) root.Children.Add(Glyph(it.Symbol, s * .5, B(Contrast(it, t))));
        else
        {
            bool full = custom || (hasPlate && t.IconRatio >= .98);
            var ph = Glyph("\uE8A5", s * .45, B(A(Colors.White, .5)));
            var img = new Image { IsHitTestVisible = false, Stretch = full ? Stretch.UniformToFill : Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            double z = full ? s : hasPlate ? s * t.IconRatio : s;
            var box = new Grid { Width = z, Height = z, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (full) box.Clip = geo;
            box.Children.Add(img); root.Children.Add(ph); root.Children.Add(box);
            if (!hasPlate) Fx(img, t, mini, s);
            Icons.Load(custom ? it.IconPath : it.Path, custom, d =>
            {
                root.Children.Remove(ph);
                // Coins arrondis assortis pour les icônes carrées pleines.
                if (!full && d.Square && t.Shape != "Carré" && t.Plate != "Aucune") box.Clip = new RectangleGeometry(new Rect(0, 0, z, z), z * .2, z * .2);
                img.Source = Icons.Filtered(d, t.Filter, t.FilterColor);
                if (plate != null && !folder && t.Plate.StartsWith("Auto")) plate.Fill = PlateBrush(it, t, d.Dom);
            });
        }
        if (plate != null) Fx(plate, t, mini, s);
        // Surface transparente pour capter la souris sur toute l'icône.
        root.Background = Brushes.Transparent;
        return root;
    }

    static void Fx(UIElement e, Theme t, bool mini, double s)
    {
        if (mini) return;
        if (t.Glow > 0) e.Effect = new DropShadowEffect { Color = C(t.GlowColor), BlurRadius = 8 + 30 * t.Glow, ShadowDepth = 0, Opacity = .4 + .6 * t.Glow };
        else if (t.Shadow > 0) e.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = s * .28, ShadowDepth = s * .05, Direction = 270, Opacity = t.Shadow };
    }

    static Brush PlateBrush(Item it, Theme t, Color dom)
    {
        if (!string.IsNullOrEmpty(it.Color)) { var c = C(it.Color); return Grad(A(Mix(c, Colors.White, .18), c.A / 255.0), A(Mix(c, Colors.Black, .12), c.A / 255.0)); }
        if (it.IsGroup) return B(A(C(t.GroupColor), Math.Max(.08, t.GroupOpacity)));
        return t.Plate switch
        {
            "Dégradé" => Grad(A(C(t.Plate1), t.PlateOpacity), A(C(t.Plate2), t.PlateOpacity)),
            "Auto pastel" => Grad(A(Mix(dom, Colors.White, .86), t.PlateOpacity), A(Mix(dom, Colors.White, .62), t.PlateOpacity)),
            "Auto sombre" => Grad(A(Mix(dom, Color.FromRgb(18, 20, 28), .62), t.PlateOpacity), A(Mix(dom, Color.FromRgb(10, 11, 16), .86), t.PlateOpacity)),
            "Verre" => Grad(A(C(t.Plate1), Math.Min(1, t.PlateOpacity * 1.6)), A(C(t.Plate1), t.PlateOpacity * .6)),
            _ => B(A(C(t.Plate1), t.PlateOpacity))
        };
    }
    static Color Contrast(Item it, Theme t)
    {
        var c = !string.IsNullOrEmpty(it.Color) ? C(it.Color) : C(it.IsGroup ? t.GroupColor : t.Plate1);
        double op = !string.IsNullOrEmpty(it.Color) ? 1 : it.IsGroup ? t.GroupOpacity : t.PlateOpacity;
        return op > .5 && (c.R * .3 + c.G * .59 + c.B * .11) > 170 ? Color.FromRgb(35, 38, 50) : Colors.White;
    }

    static UIElement Mini(Item g, double s, Theme t)
    {
        int n = t.Preview == "2 × 2" ? 2 : 3;
        var u = new UniformGrid { Rows = n, Columns = n, Margin = new Thickness(s * .13), IsHitTestVisible = false };
        double z = s * .74 / n * .84;
        foreach (var c in Store.Children(g).Take(n * n)) u.Children.Add(Art(c, z, t, null, true));
        return u;
    }

    public static TextBlock Glyph(string g, double size, Brush b) => new()
    {
        Text = g, FontFamily = Glyphs, FontSize = Math.Max(1, size), Foreground = b, IsHitTestVisible = false,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
    };

    /// Panneau de groupe (zone ou dossier ouvert), avec flou du fond.
    public static Grid Panel(Item g, double w, double h, Theme t, List<GlassRef> glass, double minOpacity = 0)
    {
        var root = new Grid { Width = w, Height = h };
        double r = Math.Min(t.GroupRadius, Math.Min(w, h) / 2);
        var geo = new RectangleGeometry(new Rect(0, 0, w, h), r, r);
        if (t.GroupGlass)
        {
            var back = P(geo, Brushes.Transparent); root.Children.Add(back);
            glass.Add(new GlassRef { Surface = back, Size = new(w, h) });
        }
        var c = C(string.IsNullOrEmpty(g.Color) ? t.GroupColor : g.Color);
        double op = Math.Max(minOpacity, string.IsNullOrEmpty(g.Color) ? t.GroupOpacity : Math.Max(.35, t.GroupOpacity));
        root.Children.Add(P(geo, B(A(c, op)), t.Outline > 0 ? B(t.OutlineColor) : null, t.Outline));
        return root;
    }

    // ---------- Fond d'écran ----------
    public static string WallpaperKey(Theme t, string path, double w, double h) =>
        string.Join("|", t.WpMode, path, t.WpFit, t.Bg1, t.Bg2, t.BgAngle, t.Blur, t.Dim, t.TintColor, t.Tint, w, h);

    public static BitmapSource Decode(string path, int width)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var ms = new MemoryStream(); fs.CopyTo(ms); ms.Position = 0;
            var b = new BitmapImage(); b.BeginInit(); b.StreamSource = ms; b.CacheOption = BitmapCacheOption.OnLoad;
            if (width > 0) b.DecodePixelWidth = width;
            b.EndInit(); b.Freeze(); return b;
        }
        catch { return null; }
    }

    static RenderTargetBitmap Render(int w, int h, Action<DrawingContext> draw, double blur, Action<DrawingContext> over = null)
    {
        var root = new ContainerVisual();
        var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
        using (var dc = v.RenderOpen()) draw(dc);
        if (blur > 0) v.Effect = new BlurEffect { Radius = blur, RenderingBias = RenderingBias.Quality };
        root.Children.Add(v);
        if (over != null) { var o = new DrawingVisual(); using (var dc = o.RenderOpen()) over(dc); root.Children.Add(o); }
        var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(root); r.Freeze(); return r;
    }

    /// Compose le fond final (image + flou + teinte + assombrissement) et sa version floutée pour l'effet verre.
    public static BitmapSource Bake(Theme t, string path, int w, int h)
    {
        var src = path == null ? null : Decode(path, w);
        double k = t.Blur >= 4 ? 4 : 1;                    // flou calculé en quart de résolution : rapide et invisible
        int bw = (int)(w / k), bh = (int)(h / k); double pad = t.Blur > 0 ? t.Blur / k * 1.5 : 0;
        var baseImg = Render(bw, bh, dc =>
        {
            var full = new Rect(-pad, -pad, bw + 2 * pad, bh + 2 * pad);
            dc.DrawRectangle(t.WpMode == "Couleur" ? B(t.Bg1) : Grad(C(t.Bg1), C(t.Bg2), t.BgAngle), null, full);
            if (src == null) return;
            double iw = src.PixelWidth, ih = src.PixelHeight;
            if (t.WpFit == "Étirer") { dc.DrawImage(src, full); return; }
            double f = t.WpFit == "Ajuster" ? Math.Min(full.Width / iw, full.Height / ih) : Math.Max(full.Width / iw, full.Height / ih);
            dc.DrawImage(src, new Rect((bw - iw * f) / 2, (bh - ih * f) / 2, iw * f, ih * f));
        }, t.Blur / k);
        var res = t.Dim <= 0 && t.Tint <= 0 && k == 1 ? baseImg : Render(w, h, dc => dc.DrawImage(baseImg, new Rect(0, 0, w, h)), 0, dc =>
        {
            if (t.Tint > 0) dc.DrawRectangle(B(A(C(t.TintColor), t.Tint)), null, new Rect(0, 0, w, h));
            if (t.Dim > 0) dc.DrawRectangle(B(A(Colors.Black, t.Dim)), null, new Rect(0, 0, w, h));
        });
        GlassBmp = Render(w / 6, h / 6, dc => dc.DrawImage(res, new Rect(-12, -12, w / 6 + 24, h / 6 + 24)), 9);
        return res;
    }
}
