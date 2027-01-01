namespace BureauPlus;

/// Élément visuel posé sur le bureau.
public class Node : Grid
{
    public Item It; public List<GlassRef> Glass = new();
    public void MoveTo(double x, double y, Point layer)
    {
        Canvas.SetLeft(this, x); Canvas.SetTop(this, y);
        foreach (var g in Glass) Look.PlaceGlass(g, new Point(x + layer.X, y + layer.Y));
    }
}

public class Tile : Node
{
    public FrameworkElement Art; public TextBlock Label; readonly Rectangle sel, over; bool selected; public bool NoHover;
    static Theme T => Store.T;

    public Tile(Item it, bool onDesk, double cellW, double cellH, double size = 0)
    {
        It = it; Width = cellW; Height = cellH; Background = Brushes.Transparent; ToolTip = null;
        if (size <= 0) size = T.Size;
        double s = size * Math.Clamp(it.Scale, .5, 2);
        sel = new Rectangle { RadiusX = 8, RadiusY = 8, Margin = new(2, 0, 2, 0), Fill = Look.B(Look.A(Look.C(T.Accent), .38)), Stroke = Look.B(Look.A(Colors.White, .45)), StrokeThickness = 1, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        over = new Rectangle { RadiusX = 14, RadiusY = 14, Width = s + 14, Height = s + 14, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, -1, 0, 0), Stroke = Look.B(T.Accent), StrokeThickness = 3, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        double top = 5 + (size - s) / 2;
        Art = Look.Art(it, s, T, onDesk ? Glass : null);
        Art.VerticalAlignment = VerticalAlignment.Top; Art.HorizontalAlignment = HorizontalAlignment.Center; Art.Margin = new(0, top, 0, 0);
        foreach (var g in Glass) g.Offset = new((cellW - s) / 2, top);
        Label = new TextBlock
        {
            Text = it.Label, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
            FontFamily = new FontFamily(T.Font), FontSize = T.FontSize, FontWeight = T.Bold ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = Look.B(onDesk ? T.LabelColor : T.GroupTextColor), MaxHeight = T.FontSize * 2.75, VerticalAlignment = VerticalAlignment.Top,
            Margin = new(3, size + 10, 3, 0), IsHitTestVisible = false, Visibility = T.LabelMode == "Jamais" ? Visibility.Collapsed : Visibility.Visible,
            Opacity = T.LabelMode == "Survol" ? 0 : 1
        };
        if (T.LabelShadow) Label.Effect = new DropShadowEffect { BlurRadius = 5, ShadowDepth = 1, Direction = 270, Opacity = .85, Color = Colors.Black };
        Children.Add(sel); Children.Add(Art); Children.Add(over); Children.Add(Label);
        Art.RenderTransformOrigin = new(.5, .5);
        Art.RenderTransform = new TransformGroup { Children = { new ScaleTransform(1, 1), new TranslateTransform(), new RotateTransform() } };
        MouseEnter += (_, _) => Hover(true); MouseLeave += (_, _) => Hover(false);
    }

    public bool Selected { get => selected; set { selected = value; sel.Visibility = value ? Visibility.Visible : Visibility.Collapsed; if (T.LabelMode == "Survol") Label.Opacity = value ? 1 : 0; } }
    public bool Target { set => over.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }

    void Hover(bool on)
    {
        if (NoHover) return;
        if (T.LabelMode == "Survol" && !selected) Label.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(130)));
        var g = (TransformGroup)Art.RenderTransform;
        IEasingFunction ease = T.Hover == "Rebond" ? new BackEase { Amplitude = 1.1, EasingMode = EasingMode.EaseOut } : new CubicEase { EasingMode = EasingMode.EaseOut };
        DoubleAnimation To(double v) => new(v, TimeSpan.FromMilliseconds(T.Hover == "Rebond" ? 280 : 150)) { EasingFunction = ease };
        switch (T.Hover)
        {
            case "Zoom": case "Rebond":
                g.Children[0].BeginAnimation(ScaleTransform.ScaleXProperty, To(on ? 1.12 : 1));
                g.Children[0].BeginAnimation(ScaleTransform.ScaleYProperty, To(on ? 1.12 : 1)); break;
            case "Élever": g.Children[1].BeginAnimation(TranslateTransform.YProperty, To(on ? -5 : 0)); break;
            case "Incliner": g.Children[2].BeginAnimation(RotateTransform.AngleProperty, To(on ? -7 : 0)); break;
        }
    }
}

/// Groupe toujours ouvert, façon "zone".
public class Zone : Node
{
    public WrapPanel Wrap;
    readonly Rectangle over;
    public Zone(Item it, Action toggle, Action resized)
    {
        It = it; var t = Store.T;
        double h = it.Collapsed ? Organizer.Header : it.H;
        Width = it.W; Height = h;
        Children.Add(Look.Panel(it, it.W, h, t, Glass));
        var dock = new DockPanel();
        var head = new DockPanel { Height = Organizer.Header, Background = Brushes.Transparent, Cursor = Cursors.SizeAll };
        var chev = new Button { Content = Look.Glyph(it.Collapsed ? "\uE70D" : "\uE70E", 11, Look.B(t.GroupTextColor)), Width = 28, Height = 26, Margin = new(0, 0, 6, 0), Padding = new(0), Background = Brushes.Transparent, BorderThickness = new(0), Cursor = Cursors.Hand, Focusable = false, ToolTip = it.Collapsed ? "Déplier" : "Replier" };
        chev.Click += (_, _) => toggle();
        DockPanel.SetDock(chev, Dock.Right); head.Children.Add(chev);
        if (!string.IsNullOrEmpty(it.Symbol)) { var gl = Look.Glyph(it.Symbol, 15, Look.B(t.GroupTextColor)); gl.Margin = new(12, 0, 0, 0); head.Children.Add(gl); }
        head.Children.Add(new TextBlock { Text = it.Label, FontFamily = new(t.Font), FontWeight = FontWeights.SemiBold, FontSize = t.FontSize + 1.5, Foreground = Look.B(t.GroupTextColor), VerticalAlignment = VerticalAlignment.Center, Margin = new(12, 0, 4, 0), TextTrimming = TextTrimming.CharacterEllipsis });
        DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);
        Wrap = new WrapPanel { Margin = new(6, 0, 6, 6) };
        if (!it.Collapsed)
        {
            foreach (var c in Store.Children(it)) Wrap.Children.Add(new Tile(c, false, Organizer.CellW, Organizer.CellH));
            dock.Children.Add(new ScrollViewer { Content = Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Background = Brushes.Transparent });
        }
        Children.Add(dock);
        if (!it.Collapsed && !Store.Cfg.Locked)
        {
            var grip = new Thumb { Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Cursor = Cursors.SizeNWSE, Focusable = false };
            var f = new FrameworkElementFactory(typeof(Border)); f.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var tx = new FrameworkElementFactory(typeof(TextBlock)); tx.SetValue(TextBlock.TextProperty, "◢"); tx.SetValue(TextBlock.FontSizeProperty, 10.0); tx.SetValue(TextBlock.ForegroundProperty, Look.B(Look.A(Look.C(t.GroupTextColor), .5)));
            f.AppendChild(tx); grip.Template = new ControlTemplate(typeof(Thumb)) { VisualTree = f };
            grip.DragStarted += (_, _) => Store.PushUndo();
            grip.DragDelta += (_, e) =>
            {
                it.W = Width = Math.Clamp(it.W + e.HorizontalChange, Organizer.CellW + 14, Math.Max(Organizer.CellW + 14, Organizer.Area.Width - it.X));
                it.H = Height = Math.Clamp(it.H + e.VerticalChange, Organizer.Header + 40, Math.Max(Organizer.Header + 40, Organizer.Area.Height - it.Y));
                Children.RemoveAt(0); Glass.Clear(); Children.Insert(0, Look.Panel(it, it.W, it.H, t, Glass));
                MoveTo(it.X, it.Y, Desk.I.LayerOffset);
            };
            grip.DragCompleted += (_, _) => resized();
            Children.Add(grip);
        }
        over = new Rectangle { RadiusX = t.GroupRadius, RadiusY = t.GroupRadius, Stroke = Look.B(t.Accent), StrokeThickness = 3, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        Children.Add(over);
    }
    public bool Target { set => over.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
}

/// Horloge, note ou carte (voir Cards).
public class Widget : Node
{
    static readonly System.Globalization.CultureInfo Fr = new("fr-FR");
    TextBlock time, date;
    public Widget(Item it)
    {
        It = it; Background = Brushes.Transparent; var t = Store.T; double k = Math.Clamp(it.Scale, .4, 3);
        var font = new FontFamily(string.IsNullOrEmpty(it.Font) ? "Segoe UI Variable Display" : it.Font);
        if (it.Kind == "clock")
        {
            var col = Look.B(string.IsNullOrEmpty(it.Color) ? "#FFFFFF" : it.Color);
            time = new TextBlock { FontSize = 84 * k, FontFamily = font, FontWeight = FontWeights.Light, Foreground = col, HorizontalAlignment = HorizontalAlignment.Center };
            date = new TextBlock { FontSize = 19 * k, FontFamily = font, Foreground = col, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, -6 * k, 0, 0) };
            var sp = new StackPanel { IsHitTestVisible = false, Margin = new(10, 0, 10, 8), Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 1, Opacity = .5 } };
            sp.Children.Add(time); sp.Children.Add(date); Children.Add(sp); Cursor = Cursors.SizeAll;
            Tick();
            Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); it.W = DesiredSize.Width; it.H = DesiredSize.Height;
        }
        else if (it.Kind != "note" && Cards.Kinds.Any(k => k.kind == it.Kind))
        {
            var c = Cards.Build(it); it.Scale = Math.Clamp(it.Scale, .4, 3); c.LayoutTransform = new ScaleTransform(it.Scale, it.Scale); Children.Add(c); it.W = c.Width * it.Scale; it.H = c.Height * it.Scale;
        }
        else
        {
            if (it.W < 60) { it.W = 230; it.H = 190; }
            double w = it.W * k, h = it.H * k; Width = w; Height = h;
            var c = Look.C(string.IsNullOrEmpty(it.Color) ? "#FFE58A" : it.Color);
            var dark = c.R * .3 + c.G * .59 + c.B * .11 < 120; var ink = Look.B(dark ? Colors.White : Color.FromRgb(45, 42, 30));
            Children.Add(new Border { Background = Look.B(c), CornerRadius = new(10), Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Direction = 270, Opacity = .3 } });
            var d = new DockPanel();
            var bar = new Border { Height = 24, Background = Look.B(Color.FromArgb(24, 0, 0, 0)), CornerRadius = new(10, 10, 0, 0), Cursor = Cursors.SizeAll };
            DockPanel.SetDock(bar, Dock.Top); d.Children.Add(bar);
            var tb = new TextBox
            {
                Text = it.Text ?? "", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new(0), Background = Brushes.Transparent, Foreground = ink, CaretBrush = ink,
                FontFamily = string.IsNullOrEmpty(it.Font) ? new("Segoe UI") : font, FontSize = 14 * k, Padding = new(10, 6, 8, 6), VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Style = null, FocusVisualStyle = null
            };
            var sv = new FrameworkElementFactory(typeof(ScrollViewer)) { Name = "PART_ContentHost" }; sv.SetValue(MarginProperty, new Thickness(10, 6, 4, 6));
            tb.Template = new ControlTemplate(typeof(TextBox)) { VisualTree = sv };
            tb.TextChanged += (_, _) => { it.Text = tb.Text; Store.SaveLater(); }; string seen = it.Text; tb.LostKeyboardFocus += (_, _) => { if (seen == it.Text) return; seen = it.Text; Desk.Changed(); };
            d.Children.Add(tb); Children.Add(d);
        }
    }
    public void Tick()
    {
        if (time == null) return;
        var n = DateTime.Now; var s = n.ToString("HH:mm"); if (time.Text == s) return;
        time.Text = s; var d = n.ToString("dddd d MMMM", Fr); date.Text = char.ToUpper(d[0]) + d[1..];
    }
}
