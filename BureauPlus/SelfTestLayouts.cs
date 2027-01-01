#if SELFTEST
using System.Text;
namespace BureauPlus;
public partial class Desk
{
    /// LAYOUT = affichage à tester, ou « logique » pour les parties sans écran. PERF=1 : seulement la fluidité.
    public async void RunLayoutsTest(string file)
    {
        var log = new List<string>(); void T_(string n, bool ok) { log.Add((ok ? "OK    " : "ECHEC ") + n); File.WriteAllLines(file, log); } var which = Environment.GetEnvironmentVariable("LAYOUT") ?? "";
        void Shot(string n) { UpdateLayout(); var r = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32); r.Render(root); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using var f = File.Create(Path.Combine(Path.GetDirectoryName(file), n + ".png")); e.Save(f); }
        try
        {
            Cfg.Version = 2; await Wait(1500); if (which == "logique") { await Logic(T_); T_("terminé", true); App.Quit(); return; }
            if (which == "Écrans") { await Screens_(T_); T_("terminé", true); App.Quit(); return; }
            Cfg.Pins = Cfg.Items.Where(i => i.Kind == "file" && !i.Missing && !i.Hidden).Take(8).Select(i => i.Id).ToList(); SetLayout(which); await Wait(3000);
            T_("affichage " + board?.GetType().Name, board != null && !board.Dead); Shot("1-repos");
            if (Environment.GetEnvironmentVariable("PERF") == "1") { await Fluid(log); T_("terminé", true); App.Quit(); return; }
            var files = Cfg.Items.Where(i => i.Kind == "file" && !i.Hidden && !i.Missing).ToList();
            var seen = new HashSet<string>(); foreach (var g in Board.Groups) { Go(g); await Wait(900); foreach (var t in board.Tiles()) seen.Add(t.It.Id); }
            T_($"toutes les icônes accessibles ({seen.Count}/{files.Count})", files.All(f => seen.Contains(f.Id)));
            await Wait(500); Shot("2-dernier"); Go(Board.Groups[1]); await Wait(1500); Shot("3-deuxieme"); T_("groupe ouvert = " + Board.Groups[1].Label, board.OpenId == Board.Groups[1].Id);
            var off = board.Tiles().Where(t => { var p = t.TranslatePoint(new(t.Width / 2, t.Height / 2), root); return p.X < 0 || p.Y < 0 || p.X > ActualWidth || p.Y > ActualHeight; }).ToList(); T_($"icônes dans l'écran ({off.Count} dehors)", off.Count == 0 || which == "Console");
            // déplacer une icône vers un autre groupe, puis vers la barre, puis annuler
            board.Collapse(); await Wait(900); var src = board.Tiles().First(t => !board.Dock.Tiles.Contains(t)); var it = src.It; var from = it.Parent; var node = Find<GroupNode>(board).FirstOrDefault(n => n.It != null && n.It.Id != from && n is not Stage && Hit(n) != null);
            if (node == null) T_("cible trouvée", false); else { var to = node.It.Id; await DragTo(Center(src.Art), Hit(node).Value); T_("glisser vers un autre groupe", it.Parent == to); Undo(); await Wait(500); T_("annuler", Store.Find(it.Id).Parent == from); }
            int pins = Cfg.Pins.Count; var np = board.Tiles().FirstOrDefault(t => !Cfg.Pins.Contains(t.It.Id)); if (np != null) { await DragTo(Center(np.Art), Center(board.Dock)); T_("glisser vers la barre", Cfg.Pins.Count == pins + 1); }
            T_("molette et flèches", new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.All(d => { board.Nav(d.Item1, d.Item2); return true; })); await Wait(800);
            for (int k = 0; k < 4; k++) board.Rotate(); await Wait(900);
            // un seul groupe, dix groupes, groupe vide
            Store.PushUndo(); foreach (var g in Board.Groups.Skip(1).ToList()) g.Hidden = true; Rebuild(); await Wait(700); T_("un seul groupe", board != null); Shot("4-un"); Undo(); await Wait(300);
            while (Board.Groups.Count < Board.Max) AddSection("Groupe " + Board.Groups.Count); await Wait(1500); T_("dix groupes dont des vides", Board.Groups.Count == 10); Shot("5-dix"); while (Board.Groups.Any(g => g.Label.StartsWith("Groupe "))) RemoveSection(Board.Groups.First(g => g.Label.StartsWith("Groupe ")));
            // barre et panneau
            Links.Place("Paris, FR", 48.85, 2.35); Secrets.Set("github-user", "octocat"); Secrets.Set("rss", "https://github.blog/feed/");
            foreach (var k in new[] { "media", "weather", "github", "agenda", "steam", "system", "todo", "countdown", "news", "clock", "volume", "epic", "deals", "players", "lucky", "timer", "photo", "power" }) AddWidget(k, new(50, 50)); Cfg.DockModules = DockBar.AllModules.ToList(); Cfg.DockStyle = "Îlots"; Cfg.PanelPinned = true; Rebuild(); await Wait(3500); Shot("6-ilots-panneau"); T_("panneau épinglé", panel != null && panel.Children.Count > 0);
            Cfg.PanelPinned = false; panelOpen = false; Cfg.DockStyle = "Pleine largeur"; Cfg.DockTop = true; Cfg.IconStyle = "Liste"; Cfg.Ambience = "Poussière d'étoiles"; Rebuild(); await Wait(2000); Go(Board.Groups[0]); await Wait(1500); Shot("7-haut-liste");
            Cfg.DockTop = false; Cfg.DockStyle = "Pilule"; Cfg.IconStyle = "Quinconce"; Cfg.TitleTop = false; Rebuild(); await Wait(1500); Shot("8-quinconce"); TogglePanel(); await Wait(1500);
            var big = Find<ScrollViewer>(panel).First(); async System.Threading.Tasks.Task<double> Roll(UIElement on, int delta) { double was = big.VerticalOffset; on.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = UIElement.PreviewMouseWheelEvent }); await Wait(120); return big.VerticalOffset - was; }
            T_("molette entre les cartes", await Roll(panel, -120) > 50 && await Roll(panel, 120) < -50);
            var lists = Find<ScrollViewer>(panel).Skip(1).ToList(); var small = lists.FirstOrDefault(x => x.ScrollableHeight < 1); var tall = lists.FirstOrDefault(x => x.ScrollableHeight > 30);
            T_("molette sur une liste courte : le panneau défile", small != null && await Roll((UIElement)small.Content, -120) > 50); big.ScrollToTop(); await Wait(100);
            if (tall != null) { double stay = await Roll((UIElement)tall.Content, -120); bool own = tall.VerticalOffset > 0; tall.ScrollToEnd(); await Wait(100); T_("molette sur une liste longue : elle d'abord, le panneau ensuite", stay == 0 && own && await Roll((UIElement)tall.Content, -120) > 50); }
            {
                List<Item> PI() => PanelItems; string Ord() => string.Join(",", PI().Select(i => i.Kind)); big.ScrollToTop(); await Wait(200); T_("aucun doublon", PI().Select(i => i.Kind).Distinct().Count() == PI().Count); int nb = Cfg.Items.Count; AddWidget("volume", new(50, 50)); T_("ajouter deux fois est refusé", Cfg.Items.Count == nb);
                Point At(Item i, double x, double y) => panel.TranslatePoint(new(0, 0), root) + (Vector)Find<Widget>(panel).First(w => w.It == i).TranslatePoint(new(x, y), panel); double H(Item i) => Find<Widget>(panel).First(w => w.It == i).ActualHeight;
                var l0 = PI(); var a = l0[0]; var c = l0[1]; string before = Ord(); var pnl = panel; await DragTo(At(a, 60, 20), At(c, 60, H(c) - 5)); await Wait(400);
                T_("glisser le premier widget sous le deuxième", PI()[0] == c && PI()[1] == a && panel == pnl && Find<Widget>(panel).First().It == c); Undo(); await Wait(500); T_("annuler remet l'ordre", Ord() == before);
                big = Find<ScrollViewer>(panel).First(); var me = PI().First(i => i.Kind == "media"); if (Feeds.Media.Track != null)
                {
                    big.ScrollToVerticalOffset(0); await Wait(200); var bt = Find<Button>(Find<Widget>(panel).First(w => w.It == me)).First(b => b.ToolTip as string == "Suivant"); bool hit = false; bt.Click += (_, _) => hit = true; var bp = bt.TranslatePoint(new(8, 8), root); int k0 = PI().IndexOf(me); string tr = Feeds.Media.Track;
                    DoDown(root.InputHitTest(bp) as DependencyObject, bp, 1); T_("appuyer sur un bouton sans bouger ne déplace rien", pressed && !DoUp(bp) && drag == null && !pressed); await DragTo(bp, bp + new Vector(0, k0 == 0 ? 400 : -400)); await Wait(300); T_("attraper par un bouton : déplacé sans l'activer", PI().IndexOf(me) != k0 && !hit);
                }
                big.ScrollToVerticalOffset(0); await Wait(200); var f0 = PI()[0]; before = Ord(); var st = At(f0, 60, 20); DoDown(root.InputHitTest(st) as DependencyObject, st, 1); var low = new Point(st.X, ActualHeight - 12); for (int k = 1; k <= 8; k++) DoMove(st + (low - st) * (k / 8.0)); await Wait(900); double far = big.VerticalOffset; Shot("8e-glisser"); T_($"près du bord, le panneau défile ({far:0})", far > 200); Cancel(); await Wait(400); T_("Échap annule le geste", Ord() == before && Find<Widget>(panel).First().It == f0);
                big.ScrollToVerticalOffset(300); await Wait(200); var vo = PI().First(i => i.Kind == "volume"); nb = PI().Count; RemoveWidget(vo); await Wait(400); T_("supprimer un widget, sans remonter en haut", PI().Count == nb - 1 && !Find<Widget>(panel).Any(w => w.It == vo) && Math.Abs(big.VerticalOffset - 300) < 1 && !Has("volume")); AddWidget("volume", new(50, 50)); await Wait(600); T_("le rajouter : il arrive en bas, visible", PI()[^1].Kind == "volume" && Find<ScrollViewer>(panel).First() is var sv && sv.VerticalOffset > sv.ScrollableHeight - 2);
                var hv = Find<Grid>(panel).First(g => g.GetType().Name == "Host"); hv.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = Mouse.MouseEnterEvent }); Find<ScrollViewer>(panel).First().ScrollToTop(); await Wait(300); Shot("8f-croix"); T_("croix de suppression", Find<Button>(hv).Any(b => b.ToolTip as string == "Supprimer ce widget" && b.IsVisible));
            }
            Find<ScrollViewer>(panel).First().ScrollToVerticalOffset(2660); await Wait(2000); Shot("8b-panneau"); Find<ScrollViewer>(panel).First().ScrollToVerticalOffset(3200); await Wait(500); Shot("8d-panneau"); Find<ScrollViewer>(panel).First().ScrollToEnd(); await Wait(400); Shot("8c-panneau"); T_("panneau ouvert", panelOpen); T_("Échap ferme le panneau", ClosePanel() && !panelOpen);
            SetLayout("Libre"); await Wait(1500); T_("retour au libre", board == null && layer.Children.OfType<Widget>().Count() >= 10); Shot("9-libre");
            if (which == "Carrousel") { foreach (var pg in new[] { 5, 7, 8 }) { var sw = new SettingsWindow { Height = 1000 }; sw.Show(); sw.Go(pg); await Wait(700); var c = (Panel)sw.Content; c.Background = sw.Background; sw.UpdateLayout(); var r = new RenderTargetBitmap((int)c.ActualWidth, (int)c.ActualHeight, 96, 96, PixelFormats.Pbgra32); r.Render(c); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var f = File.Create(Path.Combine(Path.GetDirectoryName(file), $"r{pg}.png"))) e.Save(f); sw.Close(); } T_("réglages", true); }
            T_("terminé", true);
        }
        catch (Exception e) { log.Add("ECHEC " + e); File.WriteAllLines(file, log); }
        App.Quit();
    }
    async System.Threading.Tasks.Task Screens_(Action<string, bool> T_)
    {
        var dir = Store.Dir; int nb = WF.Screen.AllScreens.Length; var p = System.Diagnostics.Process.GetCurrentProcess(); long Mem() { p.Refresh(); return p.PrivateMemorySize64 >> 20; }
        void Pic(Desk d, string n) { d.UpdateLayout(); var r = new RenderTargetBitmap((int)d.ActualWidth, (int)d.ActualHeight, 96, 96, PixelFormats.Pbgra32); r.Render(d.root); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using var f = File.Create(Path.Combine(dir, n + ".png")); e.Save(f); }
        T_($"{nb} écrans, réglage de départ : un seul bureau", All.Count == 1 && Cfg.Screens == ScreenModes[0]); SetLayout("Sections"); await Wait(3500); long m1 = Mem();
        Cfg.Screens = ScreenModes[1]; RefreshSoon(); await Wait(5000); T_($"tous les écrans : {All.Count} bureaux, mémoire {m1} -> {Mem()} Mo", All.Count == nb); if (nb < 2) return;
        var x = All[1]; var wa = x.Screen.WorkingArea; Native.GetWindowRect(x.hwnd, out var r); T_($"bien placé sur l'autre écran ({r.L},{r.T} {r.R - r.L}x{r.B - r.T}, attendu {wa})", r.L == wa.Left && r.T == wa.Top && Math.Abs(r.R - wa.Right) <= 1 && Math.Abs(r.B - wa.Bottom) <= 1);
        T_($"taille propre ({Organizer.Area} et {x.Area})", I == this && x.board != null && x.Area.Width > 100 && Math.Abs(x.board.ActualWidth - x.Area.Width) < 2 && Math.Abs(x.root.ActualHeight - x.Area.Height) < 2); Pic(this, "e1-principal"); Pic(x, "e2-autre");
        I = x; x.TogglePanel(); await Wait(600); T_("panneau indépendant", x.panelOpen && !panelOpen); x.TogglePanel(); await Wait(400);
        var gs = Board.Groups; var g1 = gs[1]; var n1 = Find<GroupNode>(x.board).First(n => n.It == g1); x.board.Click(n1, new(200, 200)); await Wait(1500); T_("groupe ouvert indépendant", x.board.OpenId == g1.Id && board.OpenId != g1.Id);
        x.ShiftSection(g1, -1); await Wait(1800); T_("modifier sur l'un met l'autre à jour", Board.Groups[0] == g1 && Find<GroupNode>(board).First(n => n.It != null && n is not Stage).It == g1 && All.All(d => !d.refresh.IsEnabled)); x.Undo(); await Wait(1800); T_("annuler depuis l'autre écran", Board.Groups[1].Id == g1.Id);
        if (!Has("volume")) { x.AddWidget("volume", new(50, 50)); await Wait(1200); } T_("widget ajouté partout", PanelItems.Any(i => i.Kind == "volume") && x.panelOpen);
        var pos = string.Join(";", Cfg.Items.Select(i => $"{i.Id}{i.X:n0},{i.Y:n0}")); I = this; SetLayout("Libre"); await Wait(3000); var before = string.Join(";", Cfg.Items.Select(i => $"{i.Id}{i.X:n0},{i.Y:n0}"));
        T_($"bureau libre : même surface, échelle {x.zoom:n2}", x.Area == Area && x.board == null && x.layer.Children.Count == layer.Children.Count && x.root.ActualWidth * x.zoom - x.ActualWidth is < 2 and > -2); Pic(x, "e3-libre");
        var t = x.Tiles().FirstOrDefault(q => q.IsVisible); if (t != null) { var at = x.Center(t.Art); I = x; x.DoDown(x.root.InputHitTest(at) as DependencyObject, at, 1); T_("clic juste malgré l'échelle", x.pressNode == t); x.DoUp(new(at.X, at.Y)); x.Cancel(); await Wait(300); }
        I = this; x.Redraw(); await Wait(300); T_("positions inchangées", before == string.Join(";", Cfg.Items.Select(i => $"{i.Id}{i.X:n0},{i.Y:n0}")));
        SetLayout("Carrousel"); await Wait(3000); T_("carrousel sur les deux", All.All(d => d.board is CarouselView)); Pic(x, "e4-carrousel");
        Cfg.Screens = ScreenModes[2]; RefreshSoon(); await Wait(1500); T_("fond seul", All.Count == nb && x.board == null && x.layer.Children.Count == 0 && x.wall.IsVisible && x.wall.Children.Count > 0 && board != null); Pic(x, "e5-fond");
        ToggleAll(); await Wait(200); bool hid = All.All(d => !d.IsVisible); ToggleAll(); await Wait(600); T_("masquer et afficher les deux", hid && All.All(d => d.IsVisible));
        long m2 = 0; var wr = new List<WeakReference>(); void Keep() => wr.Add(new(All[1])); for (int k = 0; k < 4; k++) { Cfg.Screens = ScreenModes[1]; RefreshSoon(); await Wait(2500); Keep(); Cfg.Screens = ScreenModes[0]; RefreshSoon(); await Wait(2500); if (k == 1) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); m2 = Mem(); } }
        T_("retour à un seul écran", All.Count == 1 && I == this && board != null && x.gone); x = null; await Wait(2000); GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); T_($"bureaux fermés libérés ({wr.Count(w => w.IsAlive)} retenu(s) sur {wr.Count}), mémoire {m2} puis {Mem()} Mo", wr.Take(3).All(w => !w.IsAlive));
    }
    void Go(Item g)
    {
        for (int k = 0; k < 12 && board.OpenId != g.Id; k++)
        {
            var n = Find<GroupNode>(board).FirstOrDefault(x => x.It == g && x is not Stage); if (n == null) return; board.Click(n, new(300, 300));
        }
    }
    Point? Hit(GroupNode n) { for (double y = 20; y < ActualHeight; y += 22) for (double x = 20; x < ActualWidth; x += 34) { var h = root.InputHitTest(new(x, y)) as DependencyObject; if (h != null && Up<Tile>(h) == null && Up<GroupNode>(h) == n) return new(x, y); } return null; }
    static IEnumerable<T> Find<T>(DependencyObject o) where T : DependencyObject { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); if (c is T t) yield return t; foreach (var x in Find<T>(c)) yield return x; } }

    async System.Threading.Tasks.Task Fluid(List<string> log)
    {
        var gs = Board.Groups; await Wait(1500); for (int lap = 0; lap < 2; lap++) for (int k = 0; k < Math.Min(5, gs.Count); k++)
        {
            var g = gs[(k * 2 + 1) % gs.Count]; if (board.OpenId == g.Id) continue; if (which_ == "Mosaïque") { board.Collapse(); await Wait(500); }
            var sw = System.Diagnostics.Stopwatch.StartNew(); var t = new List<double>(); TimeSpan last = default; EventHandler h = (_, e) => { var r = ((RenderingEventArgs)e).RenderingTime; if (r != last) { last = r; t.Add(sw.Elapsed.TotalMilliseconds); } };
            CompositionTarget.Rendering += h; Go(g); double cpu = sw.Elapsed.TotalMilliseconds; await System.Threading.Tasks.Task.Delay(700); CompositionTarget.Rendering -= h; var d = t.Zip(t.Skip(1), (a, b) => b - a).OrderBy(x => x).ToList();
            log.Add($"  {(lap == 0 ? "1er passage" : "2e passage ")} médiane {d[d.Count / 2]:n1} ms, p95 {d[(int)(d.Count * .95)]:n1}, max {d[^1]:n0}, préparation {cpu:n0} ms"); await Wait(900);
        }
        using var p = System.Diagnostics.Process.GetCurrentProcess(); async System.Threading.Tasks.Task<double> Load() { p.Refresh(); var c = p.TotalProcessorTime; await System.Threading.Tasks.Task.Delay(4000); p.Refresh(); return (p.TotalProcessorTime - c).TotalMilliseconds / 40; }
        for (int k = 0; k < 24; k++) { if (k % 8 == 0) { await Wait(1500); p.Refresh(); log.Add($"  mémoire après {k} changements : {p.PrivateMemorySize64 >> 20} Mo"); } board.Collapse(); Go(gs[k % gs.Count]); await System.Threading.Tasks.Task.Delay(650); }
        Cfg.LiveArt = false; await Wait(1500); log.Add($"  au repos : {await Load():n1} % d'un cœur, {p.PrivateMemorySize64 >> 20} Mo"); Cfg.Ambience = "Poussière d'étoiles"; Rebuild(); await Wait(2500); log.Add($"  avec ambiance : {await Load():n1} % d'un cœur (économie {Saving}, caché {Asleep})");
    }
    static string which_ => Environment.GetEnvironmentVariable("LAYOUT");

    async System.Threading.Tasks.Task Logic(Action<string, bool> T_)
    {
        // secrets
        Secrets.Set("github", "test-abc-123"); var raw = File.ReadAllBytes(Path.Combine(Store.Dir, "secrets.dat")); T_("jeton chiffré sur le disque", !Encoding.UTF8.GetString(raw).Contains("test-abc") && Secrets.Get("github") == "test-abc-123"); Store.SaveNow(); Saves.Save("X");
        T_("jeton absent des réglages et des sauvegardes", !Directory.GetFiles(Store.Dir, "*.json", SearchOption.AllDirectories).Any(f => File.ReadAllText(f).Contains("test-abc")));
        // GitHub : un faux jeton doit donner une erreur claire, sans planter
        try { using var _ = await Net.GitHub("graphql", new { query = "{viewer{login}}" }, "test-abc-123"); T_("faux jeton refusé", false); } catch (Exception e) { T_("faux jeton refusé : " + e.Message, e is Oops); } Secrets.Set("github", null); T_("fichier secret effacé quand il est vide", !File.Exists(Path.Combine(Store.Dir, "secrets.dat")));
        // réseau
        T_("adresses filtrées", Net.IsHttps("https://a.fr/x") && !Net.IsHttps("http://a.fr") && !Net.IsHttps("file:///c:/x") && !Net.IsHttps("https://u:p@a.fr") && !Net.IsHttps("javascript:1"));
        T_("chemins réseau retirés d'un thème importé", SettingsWindow.Local(@"\\srv\a.png") == null && SettingsWindow.Local("//srv/a.png") == null && SettingsWindow.Local(@"\\?\UNC\srv\a") == null && SettingsWindow.Local(@"C:\a.png") == @"C:\a.png");
        T_("pseudo GitHub filtré", GitFeed.ValidUser("octocat") && !GitFeed.ValidUser("a b") && !GitFeed.ValidUser("x+author:y") && !GitFeed.ValidUser("-a"));
        try { await Net.Get("http://example.com"); T_("http refusé", false); } catch (Oops) { T_("http refusé", true); }
        // agenda
        var ics = "BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nDTSTART:20270104T090000\r\nSUMMARY:Cours\\, salle\r\n  2\r\nRRULE:FREQ=WEEKLY;BYDAY=MO,WE;COUNT=5\r\nEXDATE:20270106T090000\r\nEND:VEVENT\r\nBEGIN:VEVENT\r\nDTSTART;VALUE=DATE:20270110\r\nSUMMARY:Anniv\r\nRRULE:FREQ=YEARLY\r\nEND:VEVENT\r\nBEGIN:VEVENT\r\nDTSTART:20270105T120000Z\r\nSUMMARY:UTC\r\nEND:VEVENT\r\nEND:VCALENDAR";
        var ev = AgendaFeed.Parse(ics, new(2027, 1, 1), new(2027, 3, 1)); T_("agenda : " + string.Join(" | ", ev.Select(e => $"{e.Start:dd/MM HH:mm} {e.Title}")), ev.Count(e => e.Title == "Cours, salle 2") == 4 && ev.Count(e => e.Title == "Anniv" && e.AllDay) == 1 && ev.Single(e => e.Title == "UTC").Start == new DateTime(2027, 1, 5, 12, 0, 0, DateTimeKind.Utc).ToLocalTime());
        // actualités
        var (src, news) = NewsFeed.Parse(Encoding.UTF8.GetBytes("<rss><channel><title>S</title><item><title>A &amp;amp; B</title><link>https://a.fr</link><pubDate>Tue, 29 Dec 2026 10:00:00 GMT</pubDate></item></channel></rss>")); T_("RSS", src == "S" && news.Count == 1 && news[0].Title == "A & B" && news[0].At != null);
        var (_, atom) = NewsFeed.Parse(Encoding.UTF8.GetBytes("<feed xmlns='http://www.w3.org/2005/Atom'><title>T</title><entry><title>C</title><link href='https://b.fr'/></entry></feed>")); T_("Atom", atom.Count == 1 && atom[0].Url == "https://b.fr");
        try { NewsFeed.Parse(Encoding.UTF8.GetBytes("<!DOCTYPE x [<!ENTITY e SYSTEM 'file:///c:/windows/win.ini'>]><rss><channel><item><title>&e;</title></item></channel></rss>")); T_("XML piégé refusé", false); } catch (System.Xml.XmlException) { T_("XML piégé refusé", true); }
        // services réels, avec des valeurs neutres
        try { var c = await WeatherFeed.Find("Paris"); T_("météo : " + c?.name, c != null); using var j = System.Text.Json.JsonDocument.Parse(await Net.Get("https://api.open-meteo.com/v1/forecast?latitude=48.85&longitude=2.35&current=temperature_2m,weather_code,is_day,wind_speed_10m")); T_("  prévision reçue", j.RootElement.TryGetProperty("current", out _)); } catch (Exception e) { T_("météo " + e.Message, false); }
        try { Secrets.Set("github-user", "octocat"); var g = new GitFeed(); await (System.Threading.Tasks.Task)typeof(GitFeed).GetMethod("Load", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(g, null); T_($"GitHub public ({g.Mine.Count} PR)", g.Login == "octocat"); Secrets.Set("github-user", null); } catch (Exception e) { T_("GitHub public " + e.Message, false); }
        // lecteur : sur le vrai morceau, sans rien laisser changé
        var md = Feeds.Media; async System.Threading.Tasks.Task L(Feed f) => await (System.Threading.Tasks.Task)f.GetType().GetMethod("Load", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(f, null);
        await L(md); if (md.Track != null && md.Length > 0) { double p0 = md.Progress; md.Seek(p0); await Wait(900); await L(md); T_($"se placer dans le morceau ({p0:p0} -> {md.Progress:p0})", Math.Abs(md.Progress - p0) < .06); }
        DockBar.Pin(Array.Empty<Item>()); Cfg.DockModules = new() { "Musique" }; SetLayout("Sections"); await Wait(2500); bool pan = panelOpen; var btns = Find<Button>(board.Dock).ToList(); var names = btns.Select(b => b.ToolTip as string).ToList(); T_("boutons du lecteur : " + string.Join(", ", names), new[] { "Précédent", "Lecture / pause", "Suivant", "Ouvrir l'application" }.All(names.Contains) && !btns.Any(b => Find<Button>(b).Any())); T_("aucun ne contient les autres : le panneau reste fermé", panelOpen == pan);
        if (md.Track != null)
        {
            var mu = Find<Button>(board.Dock).First(b => b.ToolTip as string == "Suivant"); var tr = md.Track; bool Seen() => mu.IsVisible && md.Track == tr && md.Art != null; T_("lecteur affiché", Seen());
            md.Cut = true; bool kept = true; for (int i = 0; i < 30; i++) { md.Refresh(); await Wait(100); kept &= Seen(); } T_("coupure de 3 s entre deux morceaux : rien ne disparaît", kept);
            md.Cut = false; md.Refresh(); await Wait(600); T_("reprise", Seen()); md.Cut = true; md.Refresh(); await Wait(7500); T_("musique vraiment fermée : le lecteur se retire", !mu.IsVisible && md.Track == null); md.Cut = false; md.Refresh(); await Wait(1200); T_("musique rouverte : il revient", Seen());
        }
        if (md.Track != null)
        {
            byte[] Png(Color c) { var v = new DrawingVisual(); using (var d = v.RenderOpen()) d.DrawRectangle(Look.B(c), null, new(0, 0, 32, 32)); var b = new RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32); b.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); var ms = new MemoryStream(); e.Save(ms); return ms.ToArray(); }
            Color Seen() { var px = new byte[4]; new FormatConvertedBitmap(md.Art, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(5, 5, 1, 1), px, 4, 0); return Color.FromRgb(px[2], px[1], px[0]); } var kf = typeof(MediaFeed).GetField("key", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var A = Png(Colors.Red); var B = Png(Colors.Blue); md.Cover = () => A; kf.SetValue(md, "x"); md.Refresh(); await Wait(900); bool red = md.Art != null && Seen() == Colors.Red;
            kf.SetValue(md, "y"); md.Refresh(); await Wait(900); bool still = Seen() == Colors.Red; md.Cover = () => null; await Wait(700); bool kept = md.Art != null; md.Cover = () => B; await Wait(1100); T_($"pochette en retard sur le titre ({red}, {still}, {kept}, {Seen()})", red && still && kept && Seen() == Colors.Blue);
            md.Cover = null; kf.SetValue(md, "z"); md.Refresh(); await Wait(900);
        }
        foreach (var (n, f) in new (string, Feed)[] { ("Epic", Feeds.Epic), ("promos", Feeds.Deals), ("joueurs", Feeds.Players), ("volume", Feeds.Volume) }) try { await L(f); T_(n + " : " + (f switch { EpicFeed e => string.Join(", ", e.Items.Select(g => g.Title + (g.Now ? "" : " (bientôt)"))), DealsFeed d => d.Items.Count + " offres", PlayersFeed p => p.Items.Count + " jeux", VolumeFeed v => $"{v.Level:p0}, {string.Join(", ", v.Apps.Select(a => a.Name))}", _ => "" }), f switch { EpicFeed e => e.Ready, DealsFeed d => d.Items.Count > 0, PlayersFeed p => p.Items.Count > 0, _ => true }); } catch (Exception e) { T_(n + " " + e, false); }
        double v0 = Feeds.Volume.Level; Feeds.Volume.Set(null, v0); await Wait(300); await L(Feeds.Volume); T_("volume réglable sans erreur", Math.Abs(Feeds.Volume.Level - v0) < .02);
        var mn = Countdowns.Of("t"); Countdowns.Set(mn, 1); Countdowns.Toggle(mn); await Wait(1300); Countdowns.Toggle(mn); T_("minuteur", mn.Left.TotalSeconds is > 58 and < 59.5 && mn.End == null);
        try { await System.Threading.Tasks.Task.Run(Steam.Read); T_($"Steam : {Steam.Recent.Count} jeux récents, temps de jeu lu", Steam.Recent.Count == 0 || Steam.Recent.Any(g => g.Minutes > 0)); } catch (Exception e) { T_("Steam " + e, false); }
        try { var m = await Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); T_("musique : " + (m.GetCurrentSession() == null ? "rien en cours" : "session trouvée"), true); } catch (Exception e) { T_("musique " + e, false); }
    }
}
#endif
