#if SELFTEST
namespace BureauPlus;
public partial class Desk
{
    public async void RunPerf(string file)
    {
        try { await Perf(file); } catch (Exception e) { File.WriteAllText(file, "ECHEC " + e); } App.Quit();
    }
    async System.Threading.Tasks.Task Perf(string file)
    {
        var log = new List<string>(); Cfg.Version = 2; await Wait(2500); if (Cfg.Layout != "Sections") SetLayout("Sections"); await Wait(2000);
        var sw = System.Diagnostics.Stopwatch.StartNew(); Rebuild(); UpdateLayout(); log.Add($"reconstruction {sw.ElapsedMilliseconds} ms, rendu {RenderCapability.Tier >> 16}"); await Wait(1500);
        if (Environment.GetEnvironmentVariable("PROBE") == "1")
        {
            async System.Threading.Tasks.Task P(string name, UIElement target, double from, double to)
            {
                await Wait(300); var t = new List<double>(); sw.Restart(); TimeSpan last = default; EventHandler h = (_, e) => { var r = ((RenderingEventArgs)e).RenderingTime; if (r != last) { last = r; t.Add(sw.Elapsed.TotalMilliseconds); } };
                target.BeginAnimation(OpacityProperty, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(300)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever }); await System.Threading.Tasks.Task.Delay(150);
                CompositionTarget.Rendering += h; await System.Threading.Tasks.Task.Delay(1300); CompositionTarget.Rendering -= h; target.BeginAnimation(OpacityProperty, null); target.Opacity = 1;
                log.Add($"  {name}: {(t.Count - 1) / (t[^1] - t[0]) * 1000:n0} images/s");
            }
            var dot = new Rectangle { Width = 12, Height = 12, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; root.Children.Add(dot);
            var full = new Rectangle { Fill = Brushes.Navy, IsHitTestVisible = false }; root.Children.Add(full); full.Visibility = Visibility.Collapsed;
            await P("point, sections visibles", dot, 1, .2); layer.Visibility = Visibility.Hidden; await P("point, écran vide", dot, 1, .2);
            full.Visibility = Visibility.Visible; await P("plein écran uni", full, 1, .9); full.Visibility = Visibility.Collapsed; layer.Visibility = Visibility.Visible;
            await P("sections entières", dot, 1, .2); full.Fill = new SolidColorBrush(Color.FromArgb(2, 0, 0, 0)); full.Visibility = Visibility.Visible; await P("tout redessiné", full, 1, .2);
            foreach (var s in sections.All) foreach (var x in s.Small) x.Visibility = Visibility.Hidden; await P("tout, sans icônes", full, 1, .2);
            sections.Dock.Visibility = Visibility.Hidden; await P("tout, sans icônes ni dock", full, 1, .2);
            foreach (var s in sections.All) foreach (var c in s.Children.OfType<ArtLayer>()) c.Visibility = Visibility.Hidden; await P("tout, sans affiches", full, 1, .2);
            File.WriteAllLines(file, log); return;
        }
        if (Environment.GetEnvironmentVariable("PROBE") == "2")
        {
            foreach (var s in sections.All) { sections.Click(s, new(300, 300)); await Wait(700); }
            var by = new Dictionary<int, List<double>>();
            for (int lap = 0; lap < 8; lap++) foreach (int hz in new[] { 0 })
            {
                Timeline.DesiredFrameRateProperty.ToString(); Board.Trace = new(); sections.Click(sections.All[(lap + 1) % sections.All.Count], new(300, 300)); await System.Threading.Tasks.Task.Delay(560); var t = Board.Trace; Board.Trace = null; await Wait(250);
                if (!by.ContainsKey(hz)) by[hz] = new(); by[hz].AddRange(t.Zip(t.Skip(1), (a, b) => b - a).Where(x => x > .5));
            }
            foreach (var (hz, d) in by) { d.Sort(); double m = d.Average(), sd = Math.Sqrt(d.Average(x => (x - m) * (x - m))); log.Add($"cadence {(hz == 0 ? "libre" : hz)}: moyenne {m:n1} ms, écart {sd:n1}, médiane {d[d.Count / 2]:n1}, p95 {d[(int)(d.Count * .95)]:n1}, pire {d[^1]:n0}, >25ms {d.Count(x => x > 25)}/{d.Count}"); }
            sections.Collapse(); await Wait(1200); long Mem() { using var p = System.Diagnostics.Process.GetCurrentProcess(); return p.PrivateMemorySize64 >> 20; }
            log.Add($"mémoire {Mem()} Mo"); for (int k = 0; k < 24; k++) { sections.Rotate(); await System.Threading.Tasks.Task.Delay(k % 8 == 7 ? 2500 : 550); if (k % 8 == 7) log.Add($"  après {k + 1} affiches : {Mem()} Mo, images vivantes {Board.Alive.Count(x => x.Item1.IsAlive)}, couches {Board.Alive.Count(x => x.Item2?.IsAlive == true)} / {Board.Alive.Count}"); }
            File.WriteAllLines(file, log); return;
        }
        double w = Organizer.Area.Width / sections.All.Count; int[] who = { 1, 4, 0, 0, 1, 1 };
        foreach (var k in who)
        {
            var s = sections.All[k]; var t = new List<double>(); sw.Restart(); TimeSpan last = default; EventHandler h = (_, e) => { var r = ((RenderingEventArgs)e).RenderingTime; if (r != last) { last = r; t.Add(sw.Elapsed.TotalMilliseconds); } };
            CompositionTarget.Rendering += h; sections.Click(s, new(300, 300)); await System.Threading.Tasks.Task.Delay(900); CompositionTarget.Rendering -= h;
            var d = t.Zip(t.Skip(1), (a, b) => b - a).ToList(); log.Add($"clic {s.It.Label}: " + string.Format("{0:n0} i/s, médiane {1:n1}, p95 {2:n1}, pire {3:n0} ms, >20ms: {4}, >33ms: {5}", d.Count / (t[^1] - t[0]) * 1000, d.OrderBy(x => x).ElementAt(d.Count / 2), d.OrderBy(x => x).ElementAt((int)(d.Count * .95)), d.Max(), d.Count(x => x > 20), d.Count(x => x > 33))); await Wait(700);
        }
        if (sections.Open != null) { sections.Collapse(); await Wait(900); }
        async System.Threading.Tasks.Task Sweep(string name)
        {
            var t = new List<double>(); sw.Restart(); TimeSpan last = default; EventHandler h = (_, e) => { var r = ((RenderingEventArgs)e).RenderingTime; if (r != last) { last = r; t.Add(sw.Elapsed.TotalMilliseconds); } };
            CompositionTarget.Rendering += h; for (int k = 0; k < 16; k++) { sections.Hover(sections.All[k % sections.All.Count], true); await System.Threading.Tasks.Task.Delay(110); } CompositionTarget.Rendering -= h;
            var d = t.Zip(t.Skip(1), (a, b) => b - a).ToList(); log.Add($"{name}: " + string.Format("{0:n0} i/s, médiane {1:n1}, p95 {2:n1}, pire {3:n0} ms, >20ms: {4}, >33ms: {5}", d.Count / (t[^1] - t[0]) * 1000, d.OrderBy(x => x).ElementAt(d.Count / 2), d.OrderBy(x => x).ElementAt((int)(d.Count * .95)), d.Max(), d.Count(x => x > 20), d.Count(x => x > 33)));
        }
        await Sweep("survol des sections"); sections.Click(sections.All[2], new(700, 300)); await Wait(900); await Sweep("survol, une ouverte");
        await Wait(1500); log.Add($"géré {GC.GetTotalMemory(true) >> 20} Mo, tas {GC.GetGCMemoryInfo().TotalCommittedBytes >> 20} Mo"); log.Add($"mémoire {System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64 >> 20} Mo");
        File.WriteAllLines(file, log);
    }
    public async void RunSectionsTest(string file)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew(); var log = new List<string>(); void T_(string n, bool ok) { log.Add($"{sw.Elapsed.TotalSeconds,5:n1}s " + (ok ? "OK    " : "ECHEC ") + n); File.WriteAllLines(file, log); }
        void Shot(string n)
        {
            var r = new RenderTargetBitmap((int)(ActualWidth * 1.25), (int)(ActualHeight * 1.25), 120, 120, PixelFormats.Pbgra32); r.Render(root);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using var f = File.Create(Path.Combine(Path.GetDirectoryName(file), n + ".png")); e.Save(f);
        }
        try
        {
            Cfg.Version = 2; await Wait(2500); int total = Cfg.Items.Count; string Pos() => string.Join(";", Cfg.Items.OrderBy(i => i.Id).Select(i => $"{i.Id}{i.X:n0},{i.Y:n0},{(i.Kind == "clock" ? 0 : i.W):n0},{i.H:n0},{i.Parent},{i.Hidden}")); var before = Pos();
            bool wasFree = Cfg.Layout != "Sections"; Saves.Save("Zones"); T_("sauvegarde + miniature", Saves.Exists("Zones") && File.Exists(Saves.Image("Zones")));
            SetLayout("Sections"); await Wait(2200);
            T_("sections : " + string.Join(", ", sections.All.Select(s => s.It.Label)), sections.All.Count == Cfg.Items.Count(i => i.IsGroup) && !Cfg.Items.Any(i => i.Docked));
            T_("« autres » en dernière section, barre vide", sections.All[^1].It == Board.Misc && sections.Dock.Tiles.Count == 0); T_("icônes seules rangées dans « autres »", !Organizer.Roots.Any(i => i.Kind == "file"));
            await Wait(900); Shot("s1-repos"); T_("aucune icône perdue", Cfg.Items.Where(i => i.Kind == "file" && !i.Hidden && !i.Missing).All(i => Tiles().Any(t => t.It == i)));
            void Click(Point p) { DoDown(root.InputHitTest(p) as DependencyObject, p, 1); DoUp(p); }
            double w = Organizer.Area.Width / sections.All.Count; var one = sections.All[1]; var c = new Point(w * 1.5, 200);
            Click(c); await Wait(170); await Wait(1100); T_("clic = ouverture", sections.Open == one && one.Flex > 2); Shot("s3-ouvert");
            Click(new(Organizer.Area.Width - 60, 300)); await Wait(1200); T_("clic sur une section réduite = bascule", sections.Open == sections.All[^1]);
            Click(new(Organizer.Area.Width - 200, 120)); await Wait(700); T_("second clic = fermeture", sections.Open == null);
            var a = sections.All[0]; var b = sections.All[2]; var it = a.Small[0].It;
            await DragTo(Center(a.Small[0].Art), new(w * 2.5, 260)); T_("glisser d'une section à l'autre", it.Parent == b.It.Id);
            it = sections.All[1].Small[0].It; await DragTo(Center(sections.All[1].Small[0].Art), Center(sections.All[1].Small[2].Art) + new Vector(4, 0)); T_("réordonner dans une section", Store.Children(sections.All[1].It).ToList().IndexOf(it) is 1 or 2);
            it = sections.All[1].Small[0].It; await DragTo(Center(sections.All[1].Small[0].Art), Center(sections.Dock)); T_("glisser vers la barre = copie", sections.Dock.Tiles.Count == 1 && sections.Dock.Tiles[0].It == it && it.Parent == sections.All[1].It.Id && sections.All[1].Small.Any(t => t.It == it));
            await DragTo(Center(sections.All[1].Small.First(t => t.It == it).Art), Center(sections.Dock)); T_("pas de doublon dans la barre", sections.Dock.Tiles.Count == 1);
            foreach (var k in new[] { 0, 3, 5 }) { var x = sections.All[k].Small[0]; await DragTo(Center(x.Art), sections.Dock.TranslatePoint(new(sections.Dock.ActualWidth - 6, 30), root)); }
            T_("4 raccourcis dans l'ordre", sections.Dock.Tiles.Count == 4 && sections.Dock.Tiles[0].It == it); Shot("s6-barre");
            var pinIds = Cfg.Pins.ToList(); await DragTo(Center(sections.Dock.Tiles[0].Art), Center(sections.Dock.Tiles[2].Art) + new Vector(8, 0)); T_("réordonner la barre", sections.Dock.Tiles[2].It.Id == pinIds[0] && sections.Dock.Tiles.Count == 4);
            var par = Store.Find(pinIds[0]).Parent; int cnt = Store.Children(sections.All[2].It).Count(); await DragTo(Center(sections.Dock.Tiles[2].Art), new(w * 2.5, 260)); T_("tirer hors de la barre = retirer, l'original ne bouge pas", sections.Dock.Tiles.Count == 3 && Store.Find(pinIds[0]).Parent == par && Store.Children(sections.All[2].It).Count() == cnt);
            Undo(); await Wait(); T_("annuler", sections.Dock.Tiles.Count == 4);
            int ns = sections.All.Count; AddSection("Test"); await Wait(700); T_("nouvelle section avant « autres »", sections.All.Count == ns + 1 && sections.All[^2].It.Label == "Test" && sections.All[^1].It == Board.Misc);
            double w7 = Organizer.Area.Width / sections.All.Count; var tt = sections.All[0].Small[0].It; Shot("s7-sept"); await DragTo(Center(sections.All[0].Small[0].Art), new(w7 * (sections.All.Count - 1.5), 300)); T_("remplir la nouvelle section", tt.Parent == sections.All[^2].It.Id);
            var own = sections.All[^2].It; ShiftSection(own, -1); T_("décaler une section", sections.All[^3].It == own); T_("« autres » non supprimable", !CanRemove(Board.Misc) && CanRemove(own));
            RemoveSection(own); await Wait(500); T_("retirer une section : icônes dans « autres »", sections.All.Count == ns && tt.Parent == Board.Misc.Id && Tiles().Any(t => t.It == tt));
            var m1 = PinsMenu(); T_("menu des raccourcis", m1.Items.Count == ns && m1.Items.Cast<MenuItem>().Sum(x => x.Items.Count) == sections.All.Sum(s => s.Small.Count));
            var dk = sections.All[0].It; dk.Docked = true; Rebuild(); T_("ancien bureau avec groupe dans la barre", !dk.Docked && sections.All[^1].It == dk); ShiftSection(dk, -9); await Wait(300);
            Click(c); await Wait(600); T_("double-clic ne referme pas", sections.Open != null); DoDown(root.InputHitTest(c) as DependencyObject, c, 2); DoUp(c); T_("  (second clic ignoré)", sections.Open != null);
            Rebuild(); T_("section ouverte conservée après actualisation", sections.Open?.It == sections.All[1].It);
            Saves.Load("Zones"); await Wait(900); if (Pos() != before || Cfg.Items.Count != total || (sections == null) != wasFree) File.WriteAllText(file + ".diff", $"libre {wasFree}/{sections == null} nb {total}/{Cfg.Items.Count}\nAVANT\n{before}\nAPRES\n{Pos()}"); T_("retour au bureau sauvegardé à l'identique", (sections == null) == wasFree && Pos() == before && Cfg.Items.Count == total);
            T_("bureau quitté gardé (auto)", Saves.Exists(Saves.Auto)); Saves.Load(Saves.Auto); await Wait(900); T_("et rechargeable", sections != null);
            SetLayout("Libre"); await Wait(); T_("disposition libre", sections == null); Cfg.Version = 0; Upgrade(); await Wait(3200); T_("passage automatique avec sauvegarde", sections != null && Saves.Exists("Bureau en zones") && Cfg.Version == 2);
            { var pw = new SettingsWindow(); pw.Go(int.Parse(Environment.GetEnvironmentVariable("PAGE") ?? "6")); var pc = (FrameworkElement)pw.Content; pw.Content = null; var bg = new Border { Background = Look.B("#1F1F23"), Child = pc, Width = 860, Height = 820 }; System.Windows.Documents.TextElement.SetForeground(bg, Brushes.White); bg.Measure(new Size(860, 820)); bg.Arrange(new Rect(0, 0, 860, 820)); bg.UpdateLayout(); await Wait(200);
              var pr = new RenderTargetBitmap(860, 820, 96, 96, PixelFormats.Pbgra32); pr.Render(bg); var pe = new PngBitmapEncoder(); pe.Frames.Add(BitmapFrame.Create(pr)); using (var pf = File.Create(Path.Combine(Path.GetDirectoryName(file), "page.png"))) pe.Save(pf); pw.Close(); }
            T_("menus", true); Menu(this, new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right) { RoutedEvent = MouseRightButtonUpEvent, Source = sections.All[0] }); T_("menu ouvert", true);
            foreach (var n in new[] { 1, 2, 3 }) { foreach (var g in Board.Groups.Skip(n).ToList()) g.Hidden = true; Rebuild(); T_($"  {n} section(s)", sections.All.Count == n); await Wait(80); foreach (var g in Cfg.Items.Where(i => i.IsGroup)) g.Hidden = false; }
            Rebuild(); await Wait(80); T_("1 à 6 sections", sections.All.Count == Cfg.Items.Count(i => i.IsGroup));
        }
        catch (Exception e) { log.Add("ECHEC exception " + e); }
        File.WriteAllLines(file, log); App.Quit();
    }
}
#endif
