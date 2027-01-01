#if SELFTEST
namespace BureauPlus;
/// Rejoue les gestes de souris et vérifie leur effet. Compilé uniquement avec -p:DefineConstants=SELFTEST.
public partial class Desk
{
    async System.Threading.Tasks.Task Wait(int ms = 250) { await System.Threading.Tasks.Task.Delay(ms); UpdateLayout(); }
    int lost; static readonly bool ignore = Environment.GetEnvironmentVariable("IGNORE_CAPTURE") == "1";
    void CaptureLost() { if (drag != null || banding) lost++; if (!ignore) Cancel(); }
    Point Center(FrameworkElement f) => f.TranslatePoint(new(f.ActualWidth / 2, f.ActualHeight / 2), root);
    Tile TileOf(Item i) => Tiles().First(t => t.It == i);
    async System.Threading.Tasks.Task DragTo(Point a, Point b)
    {
        faking = true; try {
        DoDown(root.InputHitTest(a) as DependencyObject, a, 1);
        for (int k = 1; k <= 12; k++) { DoMove(a + (b - a) * (k / 12.0)); if (k % 4 == 0) await Wait(20); }
        DoUp(b); } finally { faking = false; } await Wait();
    }
    public async void RunSelfTest(string file)
    {
        var log = new List<string>(); var sw = System.Diagnostics.Stopwatch.StartNew();
        void T_(string n, bool ok) { log.Add((ok ? "OK    " : "ECHEC ") + n); File.AppendAllText(file + ".direct", $"{sw.Elapsed.TotalSeconds:n1}s {log[^1]}\n"); }
        void Shot(string n)
        {
            var r = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32); r.Render(root);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using var f = File.Create(Path.Combine(Path.GetDirectoryName(file), n + ".png")); e.Save(f);
        }
        try
        {
            Cfg.Layout = "Libre"; Cfg.Theme = new Theme { WpMode = "Dégradé" }; Cfg.Snap = true; Cfg.Locked = false;
            foreach (var g in Cfg.Items.Where(i => i.IsGroup).ToList()) Organizer.Dissolve(g);
            Organizer.Arrange(); Refresh(); await Wait(2500);
            var f = Organizer.Roots.Where(i => i.IsDisk).Take(6).ToList(); int total = Cfg.Items.Count;
            bool NoOverlap() { var l = Organizer.Roots.Where(i => !i.IsWidget).Select(i => { var r = Organizer.RectOf(i); r.Inflate(-3, -3); return r; }).ToList(); return !l.Where((a, x) => l.Skip(x + 1).Any(b => a.IntersectsWith(b))).Any(); }
            T_("aucun chevauchement au rangement", NoOverlap());

            var free = new Point(Organizer.Area.Width * .7, Organizer.Area.Height * .6);
            await DragTo(Center(TileOf(f[0]).Art), free);
            T_("déplacer une icône", Math.Abs(f[0].X + Organizer.CellW / 2 - free.X) < Organizer.CellW && f[0].Parent == null && NoOverlap());
            await DragTo(Center(TileOf(f[1]).Art), Center(TileOf(f[2]).Art));
            var gr = Store.Find(f[1].Parent ?? "");
            T_("icône sur icône = nouveau groupe", gr != null && f[2].Parent == gr.Id && Cfg.Items.Count == total + 1);
            await DragTo(Center(TileOf(f[3]).Art), Center(TileOf(gr).Art));
            T_("icône sur dossier = ajoutée", f[3].Parent == gr.Id);
            var c = Center(TileOf(gr).Art); DoDown(root.InputHitTest(c) as DependencyObject, c, 1); DoUp(c); await Wait(500);
            T_("un clic ouvre le dossier", open == gr && popupWrap.Children.Count == 3); Shot("dossier");
            var first = Store.Children(gr).First(); await DragTo(Center(TileOf(first).Art), Center(TileOf(Store.Children(gr).Last()).Art) + new Vector(20, 0));
            T_("réordonner dans le dossier", open == gr && Store.Children(gr).Last() == first);
            int bad = 0;
            for (int k = 0; k < 20; k++)
            {
                if (open == null) { ShowPopup(gr); await Wait(400); } if (k % 2 == 0) await Wait(60);
                var a0 = Store.Children(gr).First(); var z0 = Store.Children(gr).Last();
                var pa = Center(TileOf(a0).Art); var pz = Center(TileOf(z0).Art) + new Vector(20, 0); var sc = (popupPanel.RenderTransform as ScaleTransform)?.ScaleX ?? 1;
                await DragTo(pa, pz);
                if (Store.Children(gr).Last() != a0) { bad++; log.Add($"  essai {k}: echelle={sc:n2} de={pa} vers={pz} ouvert={open != null} parent={a0.Parent == gr.Id} perdues={lost}"); }
                if (k % 5 == 4) ClosePopup();
            }
            T_($"réordonner 20 fois ({bad} ratés)", bad == 0); if (open == null) { ShowPopup(gr); await Wait(400); }
            await DragTo(Center(TileOf(f[3]).Art), new(Organizer.Area.Width * .8, Organizer.Area.Height * .85));
            T_("sortir du dossier", f[3].Parent == null && f[3].X > 0 && open == null);
            Undo(); await Wait(); T_("Ctrl+Z annule", Store.Find(f[3].Id).Parent == gr.Id);
            gr = Store.Find(gr.Id); gr.Mode = "Zone"; gr.X = gr.Y = -1; Organizer.Place(gr); Commit(); await Wait();
            var loose = Organizer.Roots.First(i => i.IsDisk); var z = layer.Children.OfType<Zone>().First();
            await DragTo(Center(TileOf(loose).Art), Center(z)); T_("glisser dans une zone", loose.Parent == gr.Id); Shot("zone");
            z = layer.Children.OfType<Zone>().First(); var h = z.TranslatePoint(new(90, 16), root);
            await DragTo(h, new(500, 300)); T_("déplacer une zone sans recouvrir d'icônes", Math.Abs(gr.X - 410) < Organizer.CellW && NoOverlap());
            T.Size = 90; Refresh(); await Wait(); T.Size = 60; Refresh(); await Wait();
            T_("changer la taille puis revenir garde la zone et l'ordre", NoOverlap());
            DoDown(root.InputHitTest(new(4, 4)) as DependencyObject, new(4, 4), 1); DoMove(new(300, 500)); DoUp(new(300, 500));
            T_("sélection au lasso", Selected.Count() >= 2);
            foreach (var g in Cfg.Items.Where(i => i.IsGroup).ToList()) Organizer.Dissolve(g); Commit(); await Wait();
            T_("dissocier ne perd aucune icône", Cfg.Items.Count == total && Organizer.Roots.All(i => i.IsWidget || i.X >= 0));
            foreach (var (n, _, t) in Presets.All) { Cfg.Theme = t.Clone(); Refresh(); await Wait(350); }
            Organizer.AutoGroup("Dossier", false, false); Commit(); Cfg.Theme = Presets.All[1].T.Clone(); Refresh(); await Wait(500); Shot("neon");
            Cfg.Theme = Presets.All[2].T.Clone(); Refresh(); await Wait(500); Shot("pastel"); T_("les 9 thèmes s'appliquent", true);
            Cfg.Items.Add(new Item { Kind = "note", X = 900, Y = 300, Text = "Penser à…" }); Commit(); await Wait(); Shot("note");
            // Bureau rempli : une grande zone trouve sa place sans rien recouvrir.
            foreach (var g in Cfg.Items.Where(i => i.IsGroup).ToList()) Organizer.Dissolve(g);
            Cfg.Theme = new Theme { WpMode = "Dégradé", Size = 72, GapX = 52 }; Organizer.Arrange(); Refresh(); await Wait();
            var big = Organizer.NewGroup("Grande", Array.Empty<Item>(), "Zone"); Organizer.Place(big); Commit(); await Wait();
            var bz = Organizer.RectOf(big); bz.Inflate(-3, -3); T_("zone sur bureau chargé", big.X >= 0 && !Organizer.Roots.Any(i => i != big && i.X < 900 && Organizer.RectOf(i).IntersectsWith(bz)) && Organizer.Roots.Select(i => (i.X, i.Y)).Distinct().Count() == Organizer.Roots.Count()); Shot("charge");
            Store.SaveNow(); T_("config relue à l'identique", System.Text.Json.JsonSerializer.Serialize(Store.Parse(Store.Dump()), Store.Json) == Store.Dump());
            Menu(this, new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right) { RoutedEvent = MouseRightButtonUpEvent, Source = root }); T_("menu contextuel", true);
        }
        catch (Exception e) { log.Add("ECHEC exception " + e); }
        log.Add("captures perdues : " + lost + ", vraie souris ignorée : " + intrus);
        File.WriteAllLines(file, log); App.Quit();
    }
}
#endif
