using System.Collections.Specialized;
using System.Diagnostics;
using VB = Microsoft.VisualBasic.FileIO;
namespace BureauPlus;

/// La fenêtre-bureau : tout l'écran sauf la barre des tâches, toujours tout au fond.
public partial class Desk : Window
{
    static Config Cfg => Store.Cfg;
    static Theme T => Store.T;
    public Point LayerOffset;

    readonly Grid root = new() { Background = Brushes.Black };
    readonly Grid wall = new(), air = new() { IsHitTestVisible = false };
    readonly Canvas layer = new(), top = new() { IsHitTestVisible = false };
    Board board; WidgetPanel panel; bool panelOpen; Ambience ambient; string ambientKey;
    SectionsView sections => board as SectionsView;
    readonly Grid popup = new() { Visibility = Visibility.Collapsed };
    readonly Rectangle band = new() { StrokeThickness = 1, Visibility = Visibility.Collapsed, RadiusX = 3, RadiusY = 3 };
    MediaElement video; string videoPath, wallKey; IntPtr hwnd;
    readonly DispatcherTimer second = new() { Interval = TimeSpan.FromSeconds(1) }, refresh = new() { Interval = TimeSpan.FromMilliseconds(60) }, syncT = new() { Interval = TimeSpan.FromMilliseconds(400) };
    readonly List<FileSystemWatcher> watchers = new();

    Desk(string screen)
    {
        device = screen; if (!extra) Main = this; All.Add(this); I = this; Follow(); Title = "BureauPlus"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false;
        AllowDrop = true; UseLayoutRounding = true; WindowStartupLocation = WindowStartupLocation.Manual; Background = Brushes.Black;
        FontFamily = new("Segoe UI Variable Text"); Focusable = true; FocusVisualStyle = null;
        var ov = new Canvas { IsHitTestVisible = false }; ov.Children.Add(band);
        foreach (UIElement e in new UIElement[] { wall, layer, air, popup, ov, top }) root.Children.Add(e);
        Content = root;
        SourceInitialized += (_, _) => Init();
        Closing += (_, e) => { if (!App.Quitting && !gone) e.Cancel = true; };   // Alt+F4 ne ferme pas le bureau
        refresh.Tick += (_, _) => RefreshDue();
        syncT.Tick += (_, _) => { if (drag != null) return; syncT.Stop(); Sync(); Rebuild(); Others(); };
        second.Tick += (_, _) => With(Tick); second.Start();
        PreviewMouseLeftButtonDown += Down; PreviewMouseMove += Move; PreviewMouseLeftButtonUp += Up; LostMouseCapture += (_, _) => { if (!releasing) CaptureLost(); };
        MouseRightButtonUp += Menu; MouseWheel += Wheel; KeyDown += Key; DragOver += (_, e) => { e.Effects = CanDrop(e) ? DragDropEffects.Link : DragDropEffects.None; e.Handled = true; }; Drop += Dropped;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += ScreenChanged;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += PrefChanged;
        Closed += (_, _) => { Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= ScreenChanged; Microsoft.Win32.SystemEvents.UserPreferenceChanged -= PrefChanged; foreach (var w in watchers) w.Dispose(); };
        if (extra) return;
        ContentRendered += (_, _) => { Timing.Mark("bureau visible"); Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, UpdateScreens); };   // les autres écrans ne retardent pas le premier
        Watch();
    }
    void ScreenChanged(object s, EventArgs e) => Dispatcher.BeginInvoke(() =>
    {
        if (gone) return; var was = place; With(FitScreen); bool same = place == was;   // HDR, fréquence, couleurs : rien à redessiner si la place est la même
#if SELFTEST
        if (Environment.GetEnvironmentVariable("OLD") == "1") same = false;
#endif
        if (!same) With(Redraw); if (!extra) { UpdateScreens(); Guard(); }
    });
    /// Place occupée au dernier ajustement : écran, zone utile, échelle, et taille du bureau principal dont dépendent les copies.
    (System.Drawing.Rectangle bounds, System.Drawing.Rectangle work, double dpi, Size main) place;
    void PrefChanged(object s, Microsoft.Win32.UserPreferenceChangedEventArgs e) => Dispatcher.BeginInvoke(() => { if (gone) return; With(FitScreen); Soon(); });

    // ---------- Fenêtre ----------
    void Init()
    {
        hwnd = new WindowInteropHelper(this).Handle;
        // Rattachée au bureau Windows : Win+D ne la masque pas ; style outil : absente d'Alt+Tab.
        Attach();
        Native.SetWindowLongPtr(hwnd, -20, (IntPtr)((long)Native.GetWindowLongPtr(hwnd, -20) | 0x80));
        // Empêche Windows de la prendre pour une appli plein écran (ce qui cacherait la barre des tâches).
        Native.SetProp(hwnd, "NonRudeHWND", 1);
        HwndSource.FromHwnd(hwnd).AddHook(Hook);
        if (extra) { Redraw(); return; }
        FitScreen(); Sync(); Timing.Mark("fichiers listés"); Wallpaper(); Timing.Mark("fond prêt"); Refresh(); Timing.Mark("icônes posées");
    }
    bool attached;
    /// Renvoie faux si on était déjà rattaché (l'Explorateur a redémarré : il faut recréer la fenêtre).
    public bool Attach()
    {
        if (attached) return false;
        var progman = Native.FindWindow("Progman", null);
        if (progman != IntPtr.Zero) { Native.SetWindowLongPtr(hwnd, -8, progman); attached = true; With(FitScreen); }
        return true;   // lancé avant l'Explorateur : on se rattache dès qu'il est prêt
    }
    IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == 0x46) // WM_WINDOWPOSCHANGING : on reste toujours au fond
        {
            var p = System.Runtime.InteropServices.Marshal.PtrToStructure<Native.WINDOWPOS>(l);
            p.after = 1; p.flags &= ~4u;
            System.Runtime.InteropServices.Marshal.StructureToPtr(p, l, false);
        }
        else if (msg == 0x112 && ((long)w & 0xFFF0) == 0xF020) handled = true; // pas de réduction
        return IntPtr.Zero;
    }
    void FitScreen()
    {
        if (hwnd == IntPtr.Zero) return;
        var s = Screen; if (s == null) return; var wa = s.WorkingArea; var b = wa;   // zone hors barre des tâches : on ne peut donc jamais la recouvrir
        if (b == s.Bounds) b.Height--;         // barre masquée automatiquement : laisser son bord accessible
        Native.SetWindowPos(hwnd, 1, b.X, b.Y, b.Width, b.Height, 0x10);
        double k = VisualTreeHelper.GetDpi(this).DpiScaleX; free = Free; zoom = 1;
        // Bureau libre : les positions sont celles de l'écran principal, donc on montre le même bureau, réduit ou agrandi pour tenir ici.
        if (extra && Free) zoom = Math.Min(wa.Width / k / Main.Area.Width, wa.Height / k / Main.Area.Height); k *= zoom;
        if (extra) root.LayoutTransform = zoom == 1 ? Transform.Identity : new ScaleTransform(zoom, zoom);
        LayerOffset = new((wa.X - b.X) / k, (wa.Y - b.Y) / k);
        layer.Margin = new(LayerOffset.X, LayerOffset.Y, 0, 0); layer.HorizontalAlignment = HorizontalAlignment.Left; layer.VerticalAlignment = VerticalAlignment.Top;
        Organizer.Area = extra && Free ? Main.Area : new(wa.Width / k, wa.Height / k); layer.Width = Organizer.Area.Width; layer.Height = Organizer.Area.Height;
        place = (s.Bounds, wa, VisualTreeHelper.GetDpi(this).DpiScaleX, extra && Free ? Main.Area : default); Look.GlassSize = new(b.Width / k, b.Height / k);
        if (!extra) Inside();
    }
    /// Aucun élément ne reste hors de l'écran principal.
    void Inside()
    {
        foreach (var i in Organizer.Roots.Where(i => i.X >= 0))
        {
            var r = Organizer.RectOf(i);
            if (r.X > Organizer.Area.Width - 40 || r.Y > Organizer.Area.Height - 40) { i.X = -1; if (i.IsWidget) i.X = i.Y = 20; }
        }
    }
    protected override void OnDpiChanged(DpiScale a, DpiScale b) { base.OnDpiChanged(a, b); Dispatcher.BeginInvoke(() => { if (!gone) With(() => { FitScreen(); Redraw(); }); }); }

    int ticks;
    void Tick()
    {
        foreach (var w in layer.Children.OfType<Widget>()) w.Tick(); panel?.Tick();
        board?.Dock.Tick(); bool z = Asleep; if (slept && !z) Feed.Wake(); slept = z;
        if (board != null && Cfg.LiveArt && ticks % 9 == 8 && IsVisible && drag == null && !Covered() && !Game()) board.Rotate();
        ticks++;
        if (T.WpMode == "Diaporama" && slides.Count > 1 && ticks % Math.Max(5, (int)(T.WpMinutes * 60)) == 0) { slide++; Wallpaper(); Rebuild(); }
        if (video != null)
        {
            bool pause = !IsVisible || Cfg.PauseVideo && (Covered() || Game());
            if (pause && video.Tag as string != "p") { video.Pause(); video.Tag = "p"; }
            else if (!pause && video.Tag as string == "p") { video.Play(); video.Tag = null; }
        }
    }
    bool slept;
    /// Rien à montrer : widgets et animations se mettent en pause.
    public bool Asleep =>
#if SELFTEST
        !gone &&
        Environment.GetEnvironmentVariable("TEST") != "layouts" &&
#endif
        (!IsVisible || Covered());
    /// PC chargé ou sur batterie : pas d'effets décoratifs.
    public bool Saving => board?.Lite == true || Game() || WF.SystemInformation.PowerStatus.PowerLineStatus == WF.PowerLineStatus.Offline;
    bool Covered()
    {
        var f = Native.GetForegroundWindow(); if (All.Any(d => d.hwnd == f) || Native.WindowClass(f) is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;
        Native.GetWindowRect(f, out var r); if (Screen is not { } sc) return true; var wa = sc.WorkingArea;
        return r.L <= wa.Left + 2 && r.T <= wa.Top + 2 && r.R >= wa.Right - 2 && r.B >= wa.Bottom - 2;
    }

    // ---------- Fichiers réels du bureau ----------
#if SELFTEST
    static string[] Folders => Demo ? new[] { Directory.CreateDirectory(DemoDir).FullName } : RealFolders;
#else
    static string[] Folders => RealFolders;
#endif
    static string[] RealFolders => new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory }.Select(Environment.GetFolderPath).Where(Directory.Exists).ToArray();
    void Watch()
    {
        foreach (var f in Folders)
        {
            var w = new FileSystemWatcher(f) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite };
            void Soon() { syncT.Stop(); syncT.Start(); }
            w.Created += (_, _) => Dispatcher.BeginInvoke(Soon); w.Deleted += (_, _) => Dispatcher.BeginInvoke(Soon);
            w.Changed += (_, e) => Dispatcher.BeginInvoke(() => { Icons.Forget(e.FullPath); Soon(); });
            w.Renamed += (_, e) => Dispatcher.BeginInvoke(() =>
            {
                var i = Cfg.Items.FirstOrDefault(x => Same(x.Path, e.OldFullPath));
                if (i != null && !Cfg.Items.Any(x => Same(x.Path, e.FullPath))) i.Path = e.FullPath;
                Soon();
            });
            w.EnableRaisingEvents = true; watchers.Add(w);
        }
    }
    public static readonly string Explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    public void Sync()
    {
        if (Store.FirstRun)
        {
            Store.FirstRun = false;
            Cfg.Items.Add(new Item { Path = "::{645FF040-5081-101B-9F08-00AA002F954E}", Name = "Corbeille" });
            Cfg.Items.Add(new Item { Path = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", Name = "Ce PC" });
            Cfg.Items.Add(new Item { Kind = "clock", X = Math.Max(0, Organizer.Area.Width - 330), Y = 24 });
        }
        var known = Cfg.Items.Where(i => i.Path != null).Select(i => i.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var dir in Folders)
        {
            IEnumerable<string> l; try { l = Directory.GetFileSystemEntries(dir); } catch { continue; }
            foreach (var p in l)
            {
                try { if ((File.GetAttributes(p) & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue; } catch { continue; }
                if (!known.Contains(p)) Cfg.Items.Add(new Item { Path = p });
            }
        }
        foreach (var i in Cfg.Items) i.Missing = i.IsDisk && !File.Exists(i.Path) && !Directory.Exists(i.Path);
        foreach (var i in Cfg.Items) if (i.Parent != null && Store.Find(i.Parent) == null) { i.Parent = null; i.X = -1; }
        var fresh = Organizer.Roots.Where(i => i.X < 0).ToList();
        if (fresh.Count > 5 && fresh.Count == Organizer.Roots.Count(i => !i.IsWidget)) Organizer.Arrange();
        Store.SaveLater();
    }

    // ---------- Rendu ----------

    List<string> slides = new(); string slidesDir; int slide;
    string WallPath()
    {
        switch (T.WpMode)
        {
            case "Fond Windows":
                var p = Native.WindowsWallpaper();
                if (!File.Exists(p)) p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
                return File.Exists(p) ? p : null;
            case "Image": return File.Exists(T.WpPath) ? T.WpPath : null;
            case "Diaporama":
                if (slidesDir != T.WpFolder)
                {
                    slidesDir = T.WpFolder; slide = 0;
                    try { slides = Directory.EnumerateFiles(T.WpFolder).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".webp").OrderBy(_ => Random.Shared.Next()).ToList(); }
                    catch { slides = new(); }
                }
                return slides.Count > 0 ? slides[slide % slides.Count] : null;
            default: return null;
        }
    }
    void Wallpaper()
    {
        if (T.WpMode == "Vidéo" && File.Exists(T.WpPath))
        {
            var k = Look.WallpaperKey(T, T.WpPath, Look.GlassSize.Width, Look.GlassSize.Height);
            if (k == wallKey) return; wallKey = k; Look.GlassBmp = null;
            if (video == null || videoPath != T.WpPath)
            {
                StopVideo(); videoPath = T.WpPath;
                video = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close, IsMuted = true, Source = new Uri(T.WpPath) };
                video.MediaEnded += (s, _) => { ((MediaElement)s).Position = TimeSpan.Zero; ((MediaElement)s).Play(); };
                video.Play();
            }
            wall.Children.Clear();
            video.Stretch = T.WpFit switch { "Ajuster" => Stretch.Uniform, "Étirer" => Stretch.Fill, _ => Stretch.UniformToFill };
            video.Effect = T.Blur > 0 ? new BlurEffect { Radius = T.Blur, RenderingBias = RenderingBias.Performance } : null;
            wall.Children.Add(video);
            if (T.Tint > 0) wall.Children.Add(new Rectangle { Fill = Look.B(Look.A(Look.C(T.TintColor), T.Tint)) });
            if (T.Dim > 0) wall.Children.Add(new Rectangle { Fill = Look.B(Look.A(Colors.Black, T.Dim)) });
            return;
        }
        StopVideo();
        var path = WallPath(); double z = VisualTreeHelper.GetDpi(this).DpiScaleX * zoom;
        int w = Math.Max(64, (int)(Look.GlassSize.Width * z)), h = Math.Max(64, (int)(Look.GlassSize.Height * z));
        var key = Look.WallpaperKey(T, path + (path == null ? "" : File.GetLastWriteTimeUtc(path).Ticks), w, h);
        if (key == wallKey) return; wallKey = key;
        var img = new Image { Source = Look.Bake(T, path, w, h), Stretch = Stretch.Fill };
        var old = wall.Children.Cast<UIElement>().ToList();
        wall.Children.Add(img);
        if (old.Count == 0) return;
        foreach (var o in old.SkipLast(1)) wall.Children.Remove(o);
        var a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(T.WpMode == "Diaporama" ? 900 : 180));
        a.Completed += (_, _) => { if (wall.Children.Contains(img)) foreach (var o in old) wall.Children.Remove(o); };
        img.BeginAnimation(OpacityProperty, a);
    }
    void StopVideo() { if (video == null) return; wall.Children.Clear(); video.Close(); video = null; videoPath = null; }

    public void Rebuild() => With(Build);
    void Build()
    {
        if (drag != null) { Soon(); return; }
        if (free != null && free != Free) { if (extra) { FitScreen(); Wallpaper(); } else { free = Free; Inside(); } }
        var sel = Selected.Select(t => t.It.Id).ToHashSet();
        layer.Children.Clear(); var opened = board?.OpenId; if (board != null && board.GetType() != shape) opened = null; if (board != null) board.Dead = true; board = null; if (panel != null && panelAt < 1e5) panelAt = panel.Offset; panel = null; wall.Visibility = Visibility.Visible; Air(); if (bare) { ClosePopup(); return; }
        if (Board.On) Board.Normalize();
        Main.With(() => { foreach (var i in Organizer.Roots.Where(i => i.X < 0 && !i.IsWidget).ToList()) Organizer.Place(i); });
        if (Board.On && Board.Groups.Count > 0)
        {
            ClosePopup(); wall.Visibility = Visibility.Hidden; board = Board.Create(Organizer.Area.Width - (Cfg.PanelPinned ? WidgetPanel.Wide : 0), Organizer.Area.Height, opened); shape = board.GetType(); layer.Children.Add(board);
            foreach (var i in Organizer.Roots.Where(i => i.Kind == "note").ToList()) { var w = new Widget(i); w.MoveTo(Math.Min(i.X, Math.Max(0, Organizer.Area.Width - 80)), Math.Min(i.Y, Math.Max(0, Organizer.Area.Height - 80)), LayerOffset); layer.Children.Add(w); }
            foreach (var t in Tiles().Except(board.Dock.Tiles)) if (sel.Contains(t.It.Id)) t.Selected = true;
            if (panelOpen || Cfg.PanelPinned) ShowPanel(false);
            return;
        }
        foreach (var i in Organizer.Roots.OrderBy(i => i.IsZone ? 0 : i.IsWidget ? 1 : 2).ToList())
        {
            Node n = i.IsWidget ? new Widget(i)
                : i.IsZone ? new Zone(i, () => { i.Collapsed = !i.Collapsed; Commit(); }, Commit)
                : new Tile(i, true, Organizer.CellW, Organizer.CellH);
            n.MoveTo(i.X, i.Y, LayerOffset); layer.Children.Add(n);
        }
        foreach (var t in Tiles()) if (sel.Contains(t.It.Id)) t.Selected = true;
        if (open != null) { var g = Store.Find(open.Id); if (g == null || g.IsZone) ClosePopup(); else ShowPopup(g, false); }
    }
    public void Commit() { Organizer.Rebase(); Rebuild(); Store.SaveLater(); Others(); }
    void Do(Action a) { Store.PushUndo(); a(); Commit(); }
    public void Undo() { if (!Store.Undo()) return; foreach (var i in Cfg.Items) i.Missing = i.IsDisk && !File.Exists(i.Path) && !Directory.Exists(i.Path); Refresh(); App.SettingsRefresh(); }

    IEnumerable<Tile> Tiles() => board != null ? board.Tiles() : layer.Children.OfType<Tile>()
        .Concat(layer.Children.OfType<Zone>().SelectMany(z => z.Wrap.Children.OfType<Tile>()))
        .Concat(popupWrap?.Children.OfType<Tile>() ?? Enumerable.Empty<Tile>());
    IEnumerable<Tile> Selected => Tiles().Where(t => t.Selected);
    void ClearSel() { foreach (var t in Tiles()) t.Selected = false; }

    // ---------- Dossier ouvert ----------
    Item open; Grid popupPanel; WrapPanel popupWrap; DateTime openedAt;
    void ShowPopup(Item g, bool animate = true)
    {
        open = g; if (animate) openedAt = DateTime.Now;
        popup.Children.Clear(); popup.Visibility = Visibility.Visible;
        popup.Children.Add(new Rectangle { Fill = Look.B(Color.FromArgb(70, 0, 0, 0)) });
        var kids = Store.Children(g).ToList();
        double cw = Organizer.CellW, ch = Organizer.CellH;
        int cols = Math.Clamp((int)Math.Ceiling(Math.Sqrt(kids.Count * 1.7)), 3, Math.Max(3, (int)((Organizer.Area.Width - 120) / cw)));
        int rows = Math.Clamp((int)Math.Ceiling(kids.Count / (double)cols), 1, Math.Max(1, (int)((Organizer.Area.Height - 140) / ch)));
        double w = cols * cw + 36, h = rows * ch + 72;
        var r = Organizer.RectOf(g);
        double x = Math.Clamp(r.X + r.Width / 2 - w / 2, 12, Math.Max(12, Organizer.Area.Width - w - 12)), y = Math.Clamp(r.Y + r.Height / 2 - h / 2, 12, Math.Max(12, Organizer.Area.Height - h - 12));
        var glass = new List<GlassRef>();
        popupPanel = Look.Panel(g, w, h, T, glass, .22);
        foreach (var q in glass) Look.PlaceGlass(q, new(x + LayerOffset.X, y + LayerOffset.Y));
        popupPanel.Background = Brushes.Transparent; popupPanel.HorizontalAlignment = HorizontalAlignment.Left; popupPanel.VerticalAlignment = VerticalAlignment.Top;
        popupPanel.Margin = new(x + LayerOffset.X, y + LayerOffset.Y, 0, 0);
        var d = new DockPanel { Margin = new(12, 10, 12, 10) };
        var title = new TextBlock { Text = g.Label, FontFamily = new(T.Font), FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = Look.B(T.GroupTextColor), HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 2, 0, 12), Cursor = Cursors.IBeam, ToolTip = "Cliquer pour renommer", TextTrimming = TextTrimming.CharacterEllipsis };
        title.MouseLeftButtonUp += (_, _) => { if (drag == null) Rename(g); };
        DockPanel.SetDock(title, Dock.Top); d.Children.Add(title);
        popupWrap = new WrapPanel();
        foreach (var k in kids) popupWrap.Children.Add(new Tile(k, false, cw, ch));
        d.Children.Add(kids.Count == 0
            ? new TextBlock { Text = "Groupe vide : glisse des icônes dessus.", Foreground = Look.B(T.GroupTextColor), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = .8 }
            : new ScrollViewer { Content = popupWrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        popupPanel.Children.Add(d); popup.Children.Add(popupPanel);
        if (!animate) return;
        ClearSel();
        var st = new ScaleTransform(.6, .6, Math.Clamp(r.X + r.Width / 2 - x, 0, w), Math.Clamp(r.Y + r.Height / 2 - y, 0, h)); popupPanel.RenderTransform = st;
        var a = new DoubleAnimation(1, TimeSpan.FromMilliseconds(190)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        st.BeginAnimation(ScaleTransform.ScaleXProperty, a); st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        popup.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
    }
    void ClosePopup() { open = null; popupWrap = null; popupPanel = null; popup.Children.Clear(); popup.Visibility = Visibility.Collapsed; }

    // ---------- Souris ----------
    class Drag { public bool Row; public List<Item> Items = new(); public List<(FrameworkElement el, Vector off)> Ghosts = new(); public Node Big; public Vector Off; public Item From; public bool Dock; }
    Drag drag; Point press; Node pressNode; bool pressed, banding, releasing, onButton; Node hoverTarget;

    static T Up<T>(DependencyObject o) where T : DependencyObject
    {
        while (o != null && o is not T) o = o is Visual ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o);
        return o as T;
    }
    bool InPopup(Point p) => popupPanel != null && new Rect(popupPanel.Margin.Left, popupPanel.Margin.Top, popupPanel.Width, popupPanel.Height).Contains(p);

    void Down(object s, MouseButtonEventArgs e) => DoDown(e.OriginalSource as DependencyObject, e.GetPosition(root), e.ClickCount);
    void DoDown(DependencyObject src, Point at, int clicks)
    {
        // Un widget du panneau s'attrape de partout, même par un bouton : sans mouvement, le clic du bouton passe normalement.
        if (open == null && panel != null && Up<WidgetPanel>(src) == panel && Up<Widget>(src) is Widget pw && Up<TextBox>(src) == null && Up<RangeBase>(src) == null && Up<ButtonBase>(src) != null) { press = at; pressNode = pw; pressed = onButton = true; return; }
        onButton = false; if (Up<TextBox>(src) != null || Up<RangeBase>(src) != null || Up<Thumb>(src) != null || Up<ButtonBase>(src) != null || Up<ScrollBar>(src) != null) return;
        Focus(); Keyboard.Focus(this);
        press = at; pressNode = Up<Node>(src); pressed = true;
        if (open != null && !InPopup(press)) { pressed = false; if ((DateTime.Now - openedAt).TotalMilliseconds > 450) ClosePopup(); return; }
        if (panelOpen && !Cfg.PanelPinned && Up<WidgetPanel>(src) == null) { pressed = false; TogglePanel(); return; }
        if (board != null && clicks > 1) { pressed = false; return; }   // un clic suffit : le second ne relance rien
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (pressNode is Tile t)
        {
            if (ctrl) t.Selected = !t.Selected;
            else if (!t.Selected) { ClearSel(); t.Selected = true; }
            if (clicks == 2 && !ctrl && !t.It.IsGroup && !Cfg.SingleClick) { pressed = false; Launch(t.It); }
        }
        else
        {
            if (!ctrl) ClearSel();
            if (pressNode == null && open == null) { banding = true; CaptureMouse(); }
        }
    }

#if SELFTEST
    bool faking; int intrus;   // geste simulé en cours : la vraie souris est ignorée
#endif
    void Move(object s, MouseEventArgs e)
    {
#if SELFTEST
        if (faking) { if (e.LeftButton == MouseButtonState.Pressed) intrus++; return; }
#endif
        if (e.LeftButton == MouseButtonState.Pressed) DoMove(e.GetPosition(root));
    }
    void DoMove(Point p)
    {
        if (!pressed) return;
        if (banding)
        {
            var r = new Rect(press, p); Canvas.SetLeft(band, r.X); Canvas.SetTop(band, r.Y); band.Width = r.Width; band.Height = r.Height;
            band.Fill = Look.B(Look.A(Look.C(T.Accent), .22)); band.Stroke = Look.B(T.Accent); band.Visibility = Visibility.Visible;
            foreach (var t in layer.Children.OfType<Tile>()) t.Selected = r.IntersectsWith(new Rect(t.TranslatePoint(new(10, 4), root), new Size(t.Width - 20, t.Height - 12)));
            return;
        }
        if (drag == null)
        {
            if (panel != null && pressNode is Widget row && Up<WidgetPanel>(row) == panel && !Cfg.Locked && (p - press).Length >= 6)
            {
                drag = new Drag { Row = true }; releasing = true; CaptureMouse(); releasing = false; panel.Grab(row, root.TranslatePoint(press, panel)); panel.Drag(root.TranslatePoint(p, panel)); return;
            }
            if (pressNode is null or GroupNode or DockBar or WidgetPanel || Up<WidgetPanel>(pressNode) != null || Cfg.Locked || (p - press).Length < 6) return;
            StartDrag();
        }
        if (drag.Row) { panel?.Drag(root.TranslatePoint(p, panel)); return; }
        if (drag.Big != null)
        {
            var q = p - drag.Off;
            var sz = Organizer.RectOf(drag.Big.It).Size;
            drag.Big.MoveTo(Math.Clamp(q.X, 0, Math.Max(0, Organizer.Area.Width - sz.Width)), Math.Clamp(q.Y, 0, Math.Max(0, Organizer.Area.Height - sz.Height)), LayerOffset);
            return;
        }
        foreach (var (el, off) in drag.Ghosts) { Canvas.SetLeft(el, p.X + off.X); Canvas.SetTop(el, p.Y + off.Y); }
        if (open != null && !InPopup(p)) ClosePopup();   // sortir une icône du dossier
        SetTarget(TargetAt(p));
    }

    void StartDrag()
    {
        drag = new Drag();
        if (pressNode is Tile pt)
        {
            if (!pt.Selected) { ClearSel(); pt.Selected = true; }
            drag.Dock = InDock(pt); var all = Selected.Where(t => InDock(t) == drag.Dock).ToList(); all.Remove(pt); all.Insert(0, pt);
            foreach (var t in all)
            {
                var g = Look.Art(t.It, t.Art.Width, T); g.Opacity = .85;
                var o = t.Art.TranslatePoint(new(0, 0), root) - press;
                drag.Items.Add(t.It); drag.Ghosts.Add((g, o)); top.Children.Add(g); t.Opacity = .3;
            }
            drag.From = open;
        }
        else { drag.Big = pressNode; drag.Off = (Vector)press - new Vector(Canvas.GetLeft(pressNode), Canvas.GetTop(pressNode)); Panel.SetZIndex(pressNode, 50); }
        CaptureMouse();
    }

    bool InDock(Tile t) => board?.Dock.Tiles.Contains(t) == true;
    Node TargetAt(Point p)
    {
        if (open != null) return null;
        var n = Up<Node>(root.InputHitTest(p) as DependencyObject);
        if (board != null) return drag.Items.All(i => i.IsGroup) ? null : Up<DockBar>(n) ?? (Node)(drag.Dock || Up<GroupNode>(n)?.It == null ? null : Up<GroupNode>(n));   // tirer une copie hors de la barre ne déplace pas l'original
        if (n is Tile t)
        {
            if (drag.Items.Contains(t.It)) return t.It.Parent == null ? null : Up<Zone>(t);
            if (Up<Zone>(t) is Zone z) return z;
            if (drag.Items.All(i => i.IsGroup)) return null;
            // Il faut viser l'icône elle-même pour regrouper.
            var q = root.TranslatePoint(p, t.Art); return q.X >= 0 && q.Y >= 0 && q.X <= t.Art.Width && q.Y <= t.Art.Height ? t : null;
        }
        return n is Zone zz && drag.Items.Any(i => !i.IsGroup) ? zz : null;
    }
    void SetTarget(Node n)
    {
        if (n == hoverTarget) return;
        if (hoverTarget is Tile a) a.Target = false; else if (hoverTarget is Zone b) b.Target = false; else if (hoverTarget is GroupNode s0) s0.Target = false; else if (hoverTarget is DockBar k0) k0.Target = false;
        hoverTarget = n;
        if (n is Tile c) c.Target = true; else if (n is Zone d) d.Target = true; else if (n is GroupNode s1) s1.Target = true; else if (n is DockBar k1) k1.Target = true;
    }

    int IndexIn(WrapPanel w, Point p)
    {
        int k = 0;
        foreach (var t in w.Children.OfType<Tile>())
        {
            var q = root.TranslatePoint(p, t);
            if (drag.Items.Contains(t.It)) continue;
            if (q.Y < 0 || (q.Y < t.Height && q.X < t.Width / 2)) return k;
            k++;
        }
        return k;
    }

    void Up(object s, MouseButtonEventArgs e) { 
#if SELFTEST
        if (faking) { intrus++; return; }
#endif
        if (DoUp(e.GetPosition(root))) e.Handled = true; }
    bool DoUp(Point p)
    {
        if (!pressed) return false;
        var d = drag; var n = pressNode; bool wasBand = banding;
        if (d == null && onButton) { pressed = onButton = false; pressNode = null; return false; }
        if (d?.Row == true)
        {
            Release(); var order = panel?.Drop(true); if (order == null) return true;
            Store.PushUndo(); for (int x = 0; x < order.Count; x++) order[x].Order = x; Store.SaveLater(); Others(); return true;
        }
        if (d == null)
        {
            Release();
            if (n is GroupNode sc && board != null) { board.Click(sc, root.TranslatePoint(p, board)); return true; }
            if (!wasBand && n is Tile t && Keyboard.Modifiers == ModifierKeys.None && (t.It.IsGroup || Cfg.SingleClick || board != null)) { board?.LaunchFx(t); Launch(t.It); return true; }
            return false;
        }
        var target = d.Big == null ? TargetAt(p) : null; int at = 0;
        if (target is Zone z0) at = IndexIn(z0.Wrap, p); else if (open != null && popupWrap != null) at = IndexIn(popupWrap, p);
        Item over = board == null ? null : Up<Tile>(root.InputHitTest(p) as DependencyObject)?.It;
        var openNow = open; Release();
        Store.PushUndo();
        if (d.Big != null)
        {
            var i = d.Big.It; i.X = Canvas.GetLeft(d.Big); i.Y = Canvas.GetTop(d.Big);
            if (i.IsZone && Cfg.Snap) (i.X, i.Y) = SnapPt(i.X, i.Y);
            if (i.IsZone) Organizer.PushAway(i);
        }
        else if (board != null)
        {
            if (target is DockBar bar) DockBar.Pin(d.Items, bar.IndexAt(root.TranslatePoint(p, bar).X, d.Items));
            else if (d.Dock) DockBar.Unpin(d.Items);
            else if (target is GroupNode { It: var g })
            {
                var l = Store.Children(g).Where(i => !d.Items.Contains(i)).ToList(); int k = over == null ? -1 : l.IndexOf(over); if (k < 0) k = l.Count;
                foreach (var i in Enumerable.Reverse(d.Items)) Organizer.Join(i, g, k);
            }
        }
        else if (openNow != null) { foreach (var i in Enumerable.Reverse(d.Items)) Organizer.Join(i, openNow, at); }
        else if (target is Zone z) { foreach (var i in Enumerable.Reverse(d.Items)) Organizer.Join(i, z.It, at); }
        else if (target is Tile t)
        {
            if (t.It.IsGroup) foreach (var i in d.Items) Organizer.Join(i, t.It);
            else
            {
                var pos = new Point(t.It.X, t.It.Y);
                var g = Organizer.NewGroup("Nouveau groupe", new[] { t.It }.Concat(d.Items.Where(i => !i.IsGroup))); g.X = pos.X; g.Y = pos.Y;
            }
        }
        else
        {
            double lead = (Organizer.CellW - T.Size) / 2;
            var moved = d.Items.Zip(d.Ghosts).Select(x => (it: x.First, x: p.X + x.Second.off.X - LayerOffset.X - lead, y: p.Y + x.Second.off.Y - LayerOffset.Y - 5)).ToList();
            foreach (var m in moved) { m.it.Parent = null; m.it.X = m.it.Y = -1; }
            foreach (var m in moved)
            {
                if (Cfg.Snap) Organizer.Place(m.it, new(m.x, m.y));
                else { m.it.X = Math.Clamp(m.x, 0, Math.Max(0, Organizer.Area.Width - Organizer.CellW)); m.it.Y = Math.Clamp(m.y, 0, Math.Max(0, Organizer.Area.Height - Organizer.CellH)); }
            }
        }
        // Un groupe qu'on vient de vider n'a plus de raison d'être.
        if (d.From != null && openNow == null && !Cfg.Items.Any(i => i.Parent == d.From.Id)) Cfg.Items.Remove(d.From);
        Commit(); return true;
    }
    static (double, double) SnapPt(double x, double y)
    {
        double S(double v, double c) => Organizer.Margin + Math.Max(0, Math.Round((v - Organizer.Margin) / c)) * c;
        return (S(x, Organizer.CellW), S(y, Organizer.CellH));
    }
    void Release()
    {
        SetTarget(null); pressed = banding = false; pressNode = null; drag = null; top.Children.Clear(); band.Visibility = Visibility.Collapsed;
        releasing = true; if (IsMouseCaptured) ReleaseMouseCapture(); releasing = false;
    }
#if !SELFTEST
    void CaptureLost() => Cancel();   // une autre fenêtre a pris la souris : on abandonne le geste
#endif
    void Cancel() { if (!pressed) return; bool d = drag != null, row = drag?.Row == true; onButton = false; Release(); if (row) panel?.Drop(false); else if (d) Rebuild(); }

    // ---------- Dépôt depuis l'Explorateur ----------
    static bool CanDrop(DragEventArgs e) => e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText);
    void Dropped(object s, DragEventArgs e)
    {
        var p = e.GetPosition(root); var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (paths == null)
        {
            var u = (e.Data.GetData(DataFormats.UnicodeText) as string)?.Split('\n')[0].Trim();
            if (!Uri.TryCreate(u, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return;
            paths = new[] { u };
        }
        var n = Up<Node>(root.InputHitTest(p) as DependencyObject);
        var g = open ?? (n == null ? null : n is DockBar ? null : Up<DockBar>(n) != null ? null : n.It.IsGroup ? n.It : Up<GroupNode>(n)?.It ?? Up<Zone>(n)?.It);
        var bar = open == null ? Up<DockBar>(n) : null; int at = bar?.IndexAt(root.TranslatePoint(p, bar).X, Array.Empty<Item>()) ?? 0;
        Do(() =>
        {
            foreach (var f in paths)
            {
                var i = Cfg.Items.FirstOrDefault(x => Same(x.Path, f));
                if (i == null) { i = new Item { Path = f }; if (i.IsUrl) { i.Name = new Uri(f).Host.Replace("www.", ""); i.Symbol = "\uE774"; } Cfg.Items.Add(i); }
                i.Hidden = false; i.Missing = false;
                if (bar != null) { DockBar.Pin(new[] { i }, at++); continue; }   // déjà rangée : la barre n'en est qu'une copie
                if (g != null) Organizer.Join(i, g); else { i.Parent = null; i.X = -1; Organizer.Place(i, new(p.X - LayerOffset.X - Organizer.CellW / 2, p.Y - LayerOffset.Y - Organizer.CellH / 2)); }
            }
        });
    }

    // ---------- Actions ----------
    public void Play(Item i) => Start(i);
    void Launch(Item i)
    {
        if (i.IsGroup) { ShowPopup(i); return; }
        Start(i); if (open != null) ClosePopup();
    }
    static void Start(Item i, string verb = null)
    {
        try
        {
            if (i.IsSystem) { Process.Start(Explorer, i.Path); return; }
            var psi = new ProcessStartInfo(i.Path) { UseShellExecute = true };
            if (i.IsDisk) psi.WorkingDirectory = Path.GetDirectoryName(i.Path);
            if (verb != null) psi.Verb = verb;
            Process.Start(psi);
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { }   // annulé par l'utilisateur
        catch (Exception ex) { MessageBox.Show(ex.Message, "Impossible d'ouvrir " + i.Label); }
    }
    void Rename(Item i)
    {
        var n = Dialogs.Ask(i.IsGroup ? "Nom du groupe" : "Nom affiché (le fichier n'est pas renommé)", i.Label);
        if (n != null) Do(() => i.Name = n.Trim() == "" ? null : n.Trim());
    }
    void Recycle(List<Item> l)
    {
        l = l.Where(i => i.IsDisk).ToList(); if (l.Count == 0) return;
        var what = l.Count == 1 ? $"« {l[0].Label} »" : $"ces {l.Count} éléments";
        if (MessageBox.Show($"Mettre {what} à la corbeille ? Cela concerne le vrai fichier.\n\nPour seulement le cacher ici, utilise « Masquer du bureau ».", "BureauPlus", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        foreach (var i in l)
            try
            {
                if (Directory.Exists(i.Path)) VB.FileSystem.DeleteDirectory(i.Path, VB.UIOption.OnlyErrorDialogs, VB.RecycleOption.SendToRecycleBin);
                else VB.FileSystem.DeleteFile(i.Path, VB.UIOption.OnlyErrorDialogs, VB.RecycleOption.SendToRecycleBin);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { MessageBox.Show(ex.Message, "BureauPlus"); }
        Sync(); Commit();
    }
    void Copy(IEnumerable<Item> l)
    {
        var c = new StringCollection(); c.AddRange(l.Where(i => i.IsDisk).Select(i => i.Path).ToArray());
        if (c.Count > 0) try { Clipboard.SetFileDropList(c); } catch { }
    }
    void Paste()
    {
        var dir = Folders[0];
        try
        {
            foreach (string f in Clipboard.GetFileDropList())
            {
                var name = Path.GetFileName(f); var to = Path.Combine(dir, name);
                for (int k = 2; File.Exists(to) || Directory.Exists(to); k++) to = Path.Combine(dir, $"{Path.GetFileNameWithoutExtension(name)} ({k}){Path.GetExtension(name)}");
                if (Directory.Exists(f)) VB.FileSystem.CopyDirectory(f, to, VB.UIOption.AllDialogs); else VB.FileSystem.CopyFile(f, to, VB.UIOption.AllDialogs);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { MessageBox.Show(ex.Message, "BureauPlus"); }
    }
    void Create(bool folder, Point p)
    {
        var b = folder ? "Nouveau dossier" : "Nouveau document texte"; var ext = folder ? "" : ".txt";
        var name = Dialogs.Ask(folder ? "Nom du dossier (vrai dossier sur le disque)" : "Nom du document texte", b); if (string.IsNullOrWhiteSpace(name)) return;
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        var to = Path.Combine(Folders[0], name + (name.EndsWith(ext) ? "" : ext));
        if (File.Exists(to) || Directory.Exists(to)) { MessageBox.Show("Ce nom existe déjà sur le bureau.", "BureauPlus"); return; }
        try { if (folder) Directory.CreateDirectory(to); else File.WriteAllText(to, ""); } catch (Exception ex) { MessageBox.Show(ex.Message, "BureauPlus"); return; }
        var i = new Item { Path = to }; Do(() => { Cfg.Items.Add(i); Organizer.Place(i, p); });
    }
    void Group(List<Item> l, string mode)
    {
        l = l.Where(i => !i.IsGroup && !i.IsWidget).ToList(); if (l.Count == 0) return;
        var n = Dialogs.Ask("Nom du groupe", "Nouveau groupe"); if (n == null) return;
        ClosePopup();
        Do(() =>
        {
            var first = l.FirstOrDefault(i => i.X >= 0); Point? at = first == null ? null : new Point(first.X, first.Y);
            var g = Organizer.NewGroup(n, l, mode); if (board != null) Board.Append(g); Organizer.Place(g, at);
        });
    }

    void Key(object s, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox) return;
        bool ctrl = Keyboard.Modifiers == ModifierKeys.Control; var l = Selected.Select(t => t.It).ToList();
        switch (e.Key)
        {
            case System.Windows.Input.Key.Escape: if (drag != null) Cancel(); else if (open != null) ClosePopup(); else if (!ClosePanel() && board?.Collapse() != true) ClearSel(); break;
            case System.Windows.Input.Key.Left or System.Windows.Input.Key.Right or System.Windows.Input.Key.Up or System.Windows.Input.Key.Down when board != null && open == null: board.Nav(e.Key == System.Windows.Input.Key.Left ? -1 : e.Key == System.Windows.Input.Key.Right ? 1 : 0, e.Key == System.Windows.Input.Key.Up ? -1 : e.Key == System.Windows.Input.Key.Down ? 1 : 0); break;
            case System.Windows.Input.Key.Enter: foreach (var i in l.Take(l.Count > 1 ? 10 : 1)) if (l.Count == 1 || !i.IsGroup) Launch(i); break;
            case System.Windows.Input.Key.F2: if (l.Count == 1) Rename(l[0]); break;
            case System.Windows.Input.Key.F5: Icons.ForgetAll(true); wallKey = null; Sync(); Refresh(); break;
            case System.Windows.Input.Key.Delete: if (Selected.Any(InDock)) Do(() => DockBar.Unpin(l)); else Recycle(l); break;
            case System.Windows.Input.Key.A when ctrl: foreach (var t in open != null ? popupWrap.Children.OfType<Tile>() : layer.Children.OfType<Tile>()) t.Selected = true; break;
            case System.Windows.Input.Key.Z when ctrl: Undo(); break;
            case System.Windows.Input.Key.C when ctrl: Copy(l); break;
            case System.Windows.Input.Key.V when ctrl: Paste(); break;
            case System.Windows.Input.Key.G when ctrl: Group(l, "Dossier"); break;
            case >= System.Windows.Input.Key.D1 and <= System.Windows.Input.Key.D9 when ctrl: var sv = Saves.All(); int ix = e.Key - System.Windows.Input.Key.D1; if (ix < sv.Count) Saves.Load(sv[ix]); break;
            default: return;
        }
        e.Handled = true;
    }

    // ---------- Menus ----------
    static MenuItem M(string h, string glyph, Action a, bool on = true)
    {
        var m = new MenuItem { Header = h, IsEnabled = on };
        if (glyph != null) m.Icon = new TextBlock { Text = glyph, FontFamily = Look.Glyphs, FontSize = 14 };
        if (a != null) m.Click += (_, _) => a(); return m;
    }
    static MenuItem Sub(string h, string glyph, params object[] c) { var m = M(h, glyph, null); foreach (var x in c) m.Items.Add(x); return m; }
    static MenuItem Check(string h, bool v, Action a) { var m = M(h, null, a); m.IsChecked = v; return m; }

    void Menu(object s, MouseButtonEventArgs e)
    {
        var src = e.OriginalSource as DependencyObject; if (Up<TextBox>(src) != null) return;
        var n = Up<Node>(src); var p = e.GetPosition(layer); var m = new ContextMenu(); void Add(params object[] c) { foreach (var x in c) m.Items.Add(x); }
        if (n is Tile t)
        {
            if (!t.Selected) { ClearSel(); t.Selected = true; }
            var l = Selected.Select(x => x.It).ToList(); var i = t.It; bool one = l.Count == 1;
            if (i.IsGroup && one) GroupMenu(i, Add);
            else
            {
                Add(M(one ? "Ouvrir" : $"Ouvrir les {l.Count} éléments", "\uE8E5", () => { foreach (var x in l.Where(x => !x.IsGroup)) Start(x); }));
                if (one && i.IsDisk) Add(M("Exécuter en tant qu'administrateur", "\uE7EF", () => Start(i, "runas"), Path.GetExtension(i.Path).ToLowerInvariant() is ".lnk" or ".exe" or ".bat" or ".cmd"),
                    M("Ouvrir l'emplacement", "\uE838", () => Process.Start(Explorer, $"/select,\"{i.Path}\"")));
                if (i.Path == "::{645FF040-5081-101B-9F08-00AA002F954E}") Add(M("Vider la corbeille…", "\uE74D", () => { Native.SHEmptyRecycleBin(hwnd, null, 0); Icons.Forget(i.Path); Rebuild(); }));
                if (board != null)
                {
                    bool all = l.All(x => Cfg.Pins.Contains(x.Id));
                    Add(new Separator(), all ? M("Retirer de la barre du bas", "\uE77A", () => Do(() => DockBar.Unpin(l))) : M("Ajouter à la barre du bas", "\uE718", () => Do(() => DockBar.Pin(l))), M("Nouvelle section avec…", "\uE710", () => Group(l, "Zone"), Board.Groups.Count < Board.Max));
                }
                else Add(new Separator(), M("Regrouper en dossier virtuel…", "\uF168", () => Group(l, "Dossier")), M("Regrouper en zone…", "\uE80A", () => Group(l, "Zone")));
                var groups = Cfg.Items.Where(g => g.IsGroup && g.Id != i.Parent).ToList();
                if (groups.Count > 0) Add(Sub("Déplacer vers", "\uE8DE", groups.Select(g => M(g.Label, null, () => Do(() => { foreach (var x in l) Organizer.Join(x, g); }))).ToArray<object>()));
                if (i.Parent != null && board == null) Add(M("Sortir du groupe", "\uE8A7", () => Do(() => { foreach (var x in l) { x.Parent = null; x.X = x.Y = -1; } })));
                Add(new Separator());
                if (one) Add(M("Renommer l'affichage…", "\uE8AC", () => Rename(i)), M("Personnaliser…", "\uE771", () => Dialogs.Customize(i)));
                if (l.Any(x => x.IsDisk)) Add(M("Copier", "\uE8C8", () => Copy(l)));
                Add(M("Masquer du bureau", "\uED1A", () => Do(() => { foreach (var x in l) x.Hidden = true; })));
                if (l.Any(x => x.IsDisk)) Add(M("Mettre à la corbeille…", "\uE74D", () => Recycle(l)));
                if (one && i.IsDisk) Add(M("Propriétés", "\uE946", () => Start(i, "properties")));
            }
        }
        else if (n is Zone z) GroupMenu(z.It, Add);
        else if (n is GroupNode sn && sn.It != null)
        {
            GroupMenu(sn.It, Add); var b = Sub("Bureau", "\uE7F4"); DeskMenu(c => { foreach (var x in c) b.Items.Add(x); }, p); Add(new Separator(), b);
        }
        else if (n is Widget w)
            {
            if (Up<WidgetPanel>(w) != null) { var ws = PanelItems; int k = ws.IndexOf(w.It); void Shift(int d) => Do(() => { ws.Remove(w.It); ws.Insert(k + d, w.It); for (int x = 0; x < ws.Count; x++) ws[x].Order = x; }); Add(M("Monter", "\uE70E", () => Shift(-1), k > 0), M("Descendre", "\uE70D", () => Shift(1), k < ws.Count - 1), new Separator()); }
            Add(M("Personnaliser…", "\uE771", () => Dialogs.Customize(w.It)), M("Connexions…", "\uE8A7", () => App.OpenSettings(8)), M("Supprimer ce widget", "\uE74D", () => RemoveWidget(w.It)));
        }
        else if (n is WidgetPanel) Add(Sub("Ajouter un widget", "\uE710", WidgetItems(p)), Check("Garder affiché", Cfg.PanelPinned, () => Do(() => Cfg.PanelPinned = !Cfg.PanelPinned)), M("Fermer", "\uE711", () => { if (Cfg.PanelPinned) Do(() => Cfg.PanelPinned = panelOpen = false); else ClosePanel(); }));
        else if (n is DockBar)
        {
            Add(PinsMenu(), M("Vider la barre", "\uE74D", () => Do(() => Cfg.Pins.Clear()), DockBar.Pinned.Count > 0)); var b = Sub("Bureau", "\uE7F4"); DeskMenu(c => { foreach (var x in c) b.Items.Add(x); }, p); Add(new Separator(), b);
        }
        else if (open == null) DeskMenu(Add, p);
        else return;
        m.PlacementTarget = this; m.IsOpen = true; e.Handled = true;
    }
    /// Toutes les icônes, section par section : cocher = copie dans la barre. Le menu reste ouvert pour en choisir plusieurs.
    MenuItem PinsMenu() => Sub("Choisir les raccourcis", "\uE718", Board.Groups.Select(g => Sub(g.Label.Replace("_", "__"), null, Store.Children(g).Select(i =>
    {
        var m = Check(i.Label.Replace("_", "__"), Cfg.Pins.Contains(i.Id), null); m.IsCheckable = true; m.StaysOpenOnClick = true;
        m.Click += (_, _) => Do(() => { var x = Store.Find(i.Id); if (x == null) return; if (m.IsChecked) DockBar.Pin(new[] { x }); else DockBar.Unpin(new[] { x }); }); return m;
    }).ToArray<object>())).ToArray<object>());

    // ---------- Affichages et widgets ----------
    Type shape;
    object[] LayoutItems() => Board.Layouts.Select(l => { var m = Check(l.name, Cfg.Layout == l.id, () => SetLayout(l.id)); return (object)m; }).ToArray();
    public void PickLayout(UIElement at) { var m = new ContextMenu { PlacementTarget = at, Placement = Cfg.DockTop ? PlacementMode.Bottom : PlacementMode.Top }; foreach (var x in LayoutItems()) m.Items.Add(x); m.Items.Add(new Separator()); m.Items.Add(M("Réglages de l'affichage…", "\uE713", () => App.OpenSettings(5))); m.Items.Add(M("Réglages de la barre…", "\uE713", () => App.OpenSettings(7))); m.IsOpen = true; }
    object[] WidgetItems(Point p) => Cards.Kinds.Select(k => (object)M(Has(k.kind) ? k.name + "  (déjà là)" : k.name, k.glyph, () => AddWidget(k.kind, p), !Has(k.kind))).ToArray();
    /// Un seul widget de chaque sorte, sauf les notes.
    public static bool Has(string kind) => kind != "note" && Cfg.Items.Any(i => i.Kind == kind);
    double panelAt;
    public void RemoveWidget(Item it)
    {
        Store.PushUndo(); Cfg.Items.Remove(it); if (panel?.Remove(it) == true) { Store.SaveLater(); Others(); } else Commit(); App.SettingsRefresh();
    }
    public void AddWidget(string kind, Point p)
    {
        if (Has(kind)) return; var i = new Item { Kind = kind, Order = 1000 }; if (board != null && kind != "note") { panelOpen = true; panelAt = 1e6; }
        Do(() => { i.X = Math.Clamp(p.X, 0, Math.Max(0, Organizer.Area.Width - 340)); i.Y = Math.Clamp(p.Y, 0, Math.Max(0, Organizer.Area.Height - 300)); while (Cfg.Items.Any(o => o.IsWidget && Math.Abs(o.X - i.X) < 8 && Math.Abs(o.Y - i.Y) < 8) && i.X < Organizer.Area.Width - 100) { i.X += 34; i.Y += 24; } Cfg.Items.Add(i); });
    }
    /// Les notes restent collées sur le bureau ; les autres widgets vont dans le panneau.
    static List<Item> PanelItems => Organizer.Roots.Where(i => i.IsWidget && i.Kind != "note").OrderBy(i => i.Order).ToList();
    void ShowPanel(bool animate)
    {
        if (panel != null) layer.Children.Remove(panel); panel = new WidgetPanel(Organizer.Area.Height, PanelItems, b => { var m = new ContextMenu { PlacementTarget = b, Placement = PlacementMode.Bottom }; foreach (var x in WidgetItems(new(60, 60))) m.Items.Add(x); m.IsOpen = true; }, animate ? 0 : panelAt); panelAt = 0;
        Canvas.SetLeft(panel, Organizer.Area.Width - WidgetPanel.Wide); layer.Children.Add(panel); if (!animate) return; Board.Boost(500); Board.Cache(panel); var a = new DoubleAnimation(WidgetPanel.Wide, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = Board.Out }; var pn = panel; a.Completed += (_, _) => pn.CacheMode = null; panel.Slide.BeginAnimation(TranslateTransform.XProperty, a);
    }
    public void TogglePanel() { if (Cfg.PanelPinned || board == null) return; if (panelOpen) ClosePanel(); else { panelOpen = true; ShowPanel(true); } }
    bool ClosePanel()
    {
        if (!panelOpen || Cfg.PanelPinned || panel == null) return false; panelOpen = false; var p = panel; panel = null; p.IsHitTestVisible = false; Board.Boost(400); var a = Board.Anim(WidgetPanel.Wide, 200); a.Completed += (_, _) => layer.Children.Remove(p); p.Slide.BeginAnimation(TranslateTransform.XProperty, a); return true;
    }
    void Air()
    {
        var k = Cfg.Ambience + Organizer.Area; if (k == ambientKey) return; ambientKey = k; air.Children.Clear(); ambient = null; if (Cfg.Ambience is null or "Aucune") return;
        air.Children.Add(ambient = new Ambience(Cfg.Ambience, Organizer.Area.Width, Organizer.Area.Height));
    }
    void Wheel(object s, MouseWheelEventArgs e) { if (board == null || open != null || drag != null || Up<WidgetPanel>(e.OriginalSource as DependencyObject) != null) return; if (board.Nav(0, e.Delta > 0 ? -1 : 1)) e.Handled = true; }

    // ---------- Sections ----------
    public void NewSection()
    {
        var n = Dialogs.Ask("Nom de la section", "Nouvelle section"); if (string.IsNullOrWhiteSpace(n)) return; AddSection(n.Trim());
    }
    public void AddSection(string n) => Do(() => { var g = Organizer.NewGroup(n, Array.Empty<Item>(), "Zone"); Board.Append(g); Organizer.Place(g); });
    /// Les icônes de la section retirée vont dans « autres ».
    public void RemoveSection(Item g) => Do(() => Organizer.Dissolve(g));
    public static bool CanRemove(Item g) => Board.Groups.Count > 1 && g != Board.Misc;
    public void ShiftSection(Item g, int d) => Do(() => { var l = Board.Groups; int k = l.IndexOf(g), j = Math.Clamp(k + d, 0, l.Count - 1); l.Remove(g); l.Insert(j, g); for (int x = 0; x < l.Count; x++) l[x].Order = x; });

    delegate void Adder(params object[] c);
    void DeskMenu(Adder Add, Point p)
    {
            Add(M("Embellir…", "\uE790", () => App.OpenSettings(0)), M("Personnaliser le bureau…", "\uE771", () => App.OpenSettings(1)), new Separator(),
                Sub("Affichage", "\uE8A9", LayoutItems()), SavesMenu(), new Separator());
            if (board != null) Add(M("Nouvelle section…", "\uE710", NewSection, Board.Groups.Count < Board.Max), PinsMenu(), new Separator());
            Add(
                Sub("Ranger", "\uE8CB", M("Par nom", null, () => Do(() => Organizer.Arrange("Nom"))), M("Par type", null, () => Do(() => Organizer.Arrange("Type"))), M("Par date", null, () => Do(() => Organizer.Arrange("Date"))), new Separator(),
                    M("Regrouper tout en dossiers", null, () => Do(() => Organizer.AutoGroup("Dossier", false, false))), M("Regrouper tout en zones", null, () => Do(() => Organizer.AutoGroup("Zone", false, false)))),
                Check("Aligner sur la grille", Cfg.Snap, () => Do(() => Cfg.Snap = !Cfg.Snap)), Check("Verrouiller la disposition", Cfg.Locked, () => Do(() => Cfg.Locked = !Cfg.Locked)), new Separator(),
                Sub("Ajouter", "\uE710",
                    M("Dossier virtuel", "\uF168", () => Do(() => { var g = Organizer.NewGroup("Nouveau groupe", Array.Empty<Item>()); Organizer.Place(g, p); })),
                    M("Zone", "\uE80A", () => Do(() => { var g = Organizer.NewGroup("Nouvelle zone", Array.Empty<Item>(), "Zone"); Organizer.Place(g, p); })),
                    Sub("Widget", "\uE71D", WidgetItems(p)), new Separator(),
                    M("Vrai dossier…", "\uE8B7", () => Create(true, p)), M("Document texte…", "\uE8A5", () => Create(false, p))),
                M("Coller", "\uE77F", Paste, Clipboard.ContainsFileDropList()));
            var hid = Cfg.Items.Where(i => i.Hidden && !i.Missing).ToList();
            if (hid.Count > 0) Add(Sub($"Éléments masqués ({hid.Count})", "\uE890", hid.Select(i => M(i.Label, null, () => Do(() => { i.Hidden = false; if (i.Parent == null) i.X = -1; }))).ToArray<object>()));
            Add(M("Annuler la dernière action", "\uE7A7", Undo), new Separator());
            if (WF.Screen.AllScreens.Length > 1) Add(Sub("Écrans", "\uE7F4", ScreenModes.Select(s => (object)Check(s, Cfg.Screens == s, () => { Do(() => Cfg.Screens = s); Dispatcher.BeginInvoke(UpdateScreens); App.SettingsRefresh(); })).ToArray()));
            Add(M("Paramètres d'affichage Windows", "\uE7F4", () => Process.Start(new ProcessStartInfo("ms-settings:display") { UseShellExecute = true })), M("Quitter BureauPlus", "\uE7E8", App.Quit));
    }
    static MenuItem SavesMenu()
    {
        var m = Sub("Mes bureaux", "\uE74E", M("Sauvegarder ce bureau…", null, () => { if (Saves.Ask()) App.SettingsRefresh(); })); var l = Saves.All(); if (l.Count > 0) m.Items.Add(new Separator());
        for (int k = 0; k < l.Count; k++) { var n = l[k]; var x = M(n.Replace("_", "__"), null, () => Saves.Load(n)); if (k < 9) x.InputGestureText = "Ctrl+" + (k + 1); m.Items.Add(x); }
        m.Items.Add(new Separator()); m.Items.Add(M("Gérer…", null, () => App.OpenSettings(6))); return m;
    }
    public void SetLayout(string l) { if (Cfg.Layout == l) return; try { Saves.Save(Saves.Auto); } catch (IOException) { } Do(() => { Board.Setup(l); }); FadeIn(); App.SettingsRefresh(); }
    void FadeIn() => root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)));
    /// Après le chargement d'un bureau sauvegardé.
    public void Loaded_() { ClosePopup(); if (board != null) board.Dead = true; board = null; ClearSel(); foreach (var i in Cfg.Items) if (i.X > Organizer.Area.Width - 40 || i.Y > Organizer.Area.Height - 40) i.X = i.Y = i.IsWidget ? 20 : -1; Sync(); Organizer.Rebase(); Refresh(); FadeIn(); }
    public void Thumbnail(string file)
    {
        UpdateLayout(); int w = 480, h = Math.Max(1, (int)(480 * root.ActualHeight / root.ActualWidth));
        var r = new RenderTargetBitmap(w, h, 96 * w / root.ActualWidth, 96 * w / root.ActualWidth, PixelFormats.Pbgra32); r.Render(root);
        var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using var f = File.Create(file); e.Save(f);
    }
    /// Nouveauté proposée une seule fois : l'ancien bureau est d'abord sauvegardé.
    public async void Upgrade()
    {
        if (Cfg.Version >= 2) return; bool had = Cfg.Items.Count(i => i.IsGroup) >= 3;
        if (had) { await System.Threading.Tasks.Task.Delay(1800); Saves.Save("Bureau en zones"); }
        Cfg.Version = 2; if (had) SetLayout("Sections"); Store.SaveLater();
    }
    void GroupMenu(Item g, Action<object[]> add)
    {
        if (board != null)
        {
            var gs = Board.Groups; int at = gs.IndexOf(g);
            add(new object[] { M("Décaler à gauche", "\uE76B", () => ShiftSection(g, -1), at > 0), M("Décaler à droite", "\uE76C", () => ShiftSection(g, 1), at < gs.Count - 1), M("Nouvelle section…", "\uE710", NewSection, gs.Count < Board.Max),
                M("Retirer la section (icônes dans « autres »)", "\uE74D", () => RemoveSection(g), CanRemove(g)), M("Masquer la section", "\uED1A", () => Do(() => g.Hidden = true), gs.Count > 1), new Separator(),
                M("Renommer…", "\uE8AC", () => Rename(g)), M("Personnaliser…", "\uE771", () => Dialogs.Customize(g)), M("Trier par nom", "\uE8CB", () => Do(() => { int k = 0; foreach (var c in Store.Children(g).OrderBy(c => c.Label).ToList()) c.Order = k++; })) });
            return;
        }
        add(new object[]
    {
        M(g.IsZone ? "Transformer en dossier" : "Transformer en zone", g.IsZone ? "\uF168" : "\uE80A", () => Do(() => { g.Mode = g.IsZone ? "Dossier" : "Zone"; if (g.W < 80) { g.W = Organizer.CellW * 4 + 20; g.H = Organizer.Header + Organizer.CellH * 2 + 14; } var p = new Point(g.X, g.Y); g.X = g.Y = -1; Organizer.Place(g, p); })),
        M("Renommer…", "\uE8AC", () => Rename(g)), M("Personnaliser…", "\uE771", () => Dialogs.Customize(g)),
        M("Trier par nom", "\uE8CB", () => Do(() => { int k = 0; foreach (var c in Store.Children(g).OrderBy(c => c.Label).ToList()) c.Order = k++; })), new Separator(),
        M("Dissocier (garde les icônes)", "\uE8A7", () => Do(() => Organizer.Dissolve(g)))
        });
    }
}
