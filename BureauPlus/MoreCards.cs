using System.Diagnostics;
using System.Globalization;
namespace BureauPlus;

public static partial class Cards
{
    static Border Thumb(double w, double h, string url) { var b = new Border { Width = w, Height = h, CornerRadius = new(6), Background = Line, Margin = new(0, 0, 10, 0) }; DockPanel.SetDock(b, Dock.Left); Pics.Load(url, (int)(h * 1.6), i => b.Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill }); return b; }
    static TextBlock Right(string s, Brush b = null) { var t = T(s, 12.5, true, b ?? Accent); t.Margin = new(8, 0, 12, 0); DockPanel.SetDock(t, Dock.Right); return t; }
    static StackPanel Two(string a, string b) => new() { VerticalAlignment = VerticalAlignment.Center, Children = { T(a, 13), T(b, 11.5, false, Soft) } };
    static Button Line_(Action go, string name, params UIElement[] c) { var d = new DockPanel(); foreach (var x in c) d.Children.Add(x); var b = Flat(d, go, name, 5); b.Margin = new(-5, 0, 0, 0); return b; }

    static void Epic(FrameworkElement c, ContentControl body)
    {
        var f = Feeds.Epic; f.Attach(c, () =>
        {
            if (f.Items.Count == 0) { body.Content = Empty(f.Error ?? (f.Ready ? "Aucun jeu offert en ce moment." : "Chargement…")); return; } var s = new StackPanel();
            foreach (var g in f.Items.Take(6)) s.Children.Add(Line_(() => Net.Open(g.Url), "Voir " + g.Title + " sur Epic Games", Thumb(42, 56, g.Image), Two(g.Title, g.Now ? "Gratuit jusqu'au " + g.To.ToString("ddd d MMM, HH:mm", Fr) : "À partir du " + g.From.ToString("ddd d MMM, HH:mm", Fr))));
            body.Content = Scroll(s);
        });
    }
    static void Deals(FrameworkElement c, ContentControl body)
    {
        var f = Feeds.Deals; f.Attach(c, () =>
        {
            if (f.Items.Count == 0) { body.Content = Empty(f.Error ?? "Chargement…"); return; } var s = new StackPanel();
            foreach (var g in f.Items) s.Children.Add(Line_(() => Net.Open("https://store.steampowered.com/app/" + g.Id), "Voir " + g.Name + " sur Steam", Right("-" + g.Percent + " %", Look.B("#8BD450")), Thumb(92, 35, g.Image), Two(g.Name, g.Price)));
            body.Content = Scroll(s);
        });
    }
    static void Players(FrameworkElement c, ContentControl body)
    {
        var f = Feeds.Players; f.Attach(c, () =>
        {
            if (f.Items.Count == 0) { body.Content = Empty(f.Error ?? (f.Ready ? "Aucun jeu Steam récent." : "Chargement…")); return; } var s = new StackPanel();
            foreach (var (g, n) in f.Items) { var r = new DockPanel { Margin = new(0, 5, 0, 5), Children = { Right(n.ToString("n0", Fr)), T(g.Name, 13) } }; s.Children.Add(r); } body.Content = Scroll(s);
        });
    }
    static void Volume(FrameworkElement c, ContentControl body)
    {
        var f = Feeds.Volume; string shown = null; var set = new List<Action>(); f.Attach(c, () =>
        {
            if (f.Error != null) { body.Content = Empty(f.Error); shown = null; return; } var key = string.Join("|", f.Apps.Select(a => a.Name));
            if (key != shown)
            {
                shown = key; set.Clear(); var s = new StackPanel(); Row_(null, "Général"); foreach (var n in f.Apps.Select(a => a.Name)) Row_(n, n); body.Content = Scroll(s);
                void Row_(string app, string label)
                {
                    VolumeFeed.App A() => app == null ? null : f.Apps.FirstOrDefault(x => x.Name == app); bool own = false; var gl = Look.Glyph("\uE767", 14, Brushes.White); var sl = new Slider { Minimum = 0, Maximum = 100, Width = 128, VerticalAlignment = VerticalAlignment.Center, Focusable = false, IsMoveToPointEnabled = true };
                    var mute = Flat(gl, () => { if (app != null && A() == null) return; f.Toggle(A()); Upd(); }, "Couper ou remettre le son : " + label); DockPanel.SetDock(mute, Dock.Left);
                     System.Windows.Automation.AutomationProperties.SetName(sl, "Volume " + label); DockPanel.SetDock(sl, Dock.Right); sl.ValueChanged += (_, e) => { if (own || app != null && A() == null) return; f.Set(A(), e.NewValue / 100); };
                    void Upd() { var a = A(); if (app != null && a == null) return; gl.Text = (a?.Mute ?? f.Mute) ? "\uE74F" : "\uE767"; if (sl.IsMouseCaptureWithin) return; own = true; sl.Value = (a?.Level ?? f.Level) * 100; own = false; }
                    s.Children.Add(new DockPanel { Margin = new(-6, 0, 0, 2), Children = { mute, sl, T(label, 13, app == null) } }); set.Add(Upd);
                }
            }
            foreach (var u in set) u();
        });
    }
    static void Lucky(ContentControl body)
    {
        var games = Store.Cfg.Items.Where(i => i.Kind == "file" && !i.Hidden && !i.Missing && GameArt.Of(i).tall != null).ToList(); if (games.Count == 0) { body.Content = Empty("Range des jeux Steam sur ton bureau et je choisis pour toi."); return; }
        Item cur = null; var pic = new Border { Width = 92, Height = 138, CornerRadius = new(10), Margin = new(0, 0, 14, 0), Background = Line }; DockPanel.SetDock(pic, Dock.Left); var name = T("", 16, true); name.TextWrapping = TextWrapping.Wrap; name.MaxHeight = 66; var info = T("", 12, false, Soft); info.TextWrapping = TextWrapping.Wrap;
        var go = Flat(T("Jouer", 13, true, Accent), () => Desk.I.Play(cur), "Lancer ce jeu", 7); var again = Flat(T("Un autre", 13, true), Next, "Proposer un autre jeu", 7);
        body.Content = new DockPanel { Children = { pic, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, info, new StackPanel { Orientation = Orientation.Horizontal, Margin = new(-7, 8, 0, 0), Children = { go, again } } } } } }; Next();
        void Next()
        {
            var n = games.Where(g => g != cur).DefaultIfEmpty(games[0]).ElementAt(Random.Shared.Next(Math.Max(1, games.Count - (cur == null ? 0 : 1)))); cur = n; name.Text = n.Label; info.Text = Steam.Info(n)?.Replace("   ·   ", "\n") ?? "À découvrir"; var p = GameArt.Of(n).tall;
            System.Threading.Tasks.Task.Run(() => ArtLayer.Decode(p, 220)).ContinueWith(x => body.Dispatcher.BeginInvoke(() => { if (cur == n && x.Result != null) pic.Background = new ImageBrush(x.Result) { Stretch = Stretch.UniformToFill }; }));
        }
    }
    static void Minuter(Item it, FrameworkElement c, ContentControl body)
    {
        var o = Countdowns.Of(it.Id); var big = T("", 40); big.FontWeight = FontWeights.Light; big.HorizontalAlignment = HorizontalAlignment.Center; var play = Look.Glyph("\uE768", 20, Brushes.White); var fill = new Border { Height = 4, CornerRadius = new(2), Background = Accent, HorizontalAlignment = HorizontalAlignment.Left };
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 6, 0, 0), Children = { Flat(play, () => Countdowns.Toggle(o), "Démarrer ou mettre en pause", 9), Flat(Look.Glyph("\uE72C", 15, Brushes.White), () => Countdowns.Set(o, (int)o.Total.TotalMinutes), "Remettre à zéro", 9) } }; foreach (var m in new[] { 5, 15, 25, 60 }) row.Children.Add(Flat(T(m + " min", 12.5, false, Soft), () => Countdowns.Set(o, m), m + " minutes", 7));
        body.Content = new StackPanel { Children = { big, new Grid { Margin = new(0, 4, 0, 0), Children = { new Border { Height = 4, CornerRadius = new(2), Background = Line }, fill } }, row } };
        void Upd() { var n = o.Now; int sec = (int)Math.Ceiling(n.TotalSeconds); big.Text = sec >= 3600 ? $"{sec / 3600}:{sec / 60 % 60:00}:{sec % 60:00}" : $"{sec / 60:00}:{sec % 60:00}"; play.Text = o.End != null ? "\uE769" : "\uE768"; fill.Width = o.Total.Ticks == 0 ? 0 : 286 * Math.Clamp(1 - n / o.Total, 0, 1); }
        c.Loaded += (_, _) => { Countdowns.Ticked -= Upd; Countdowns.Ticked += Upd; Upd(); }; c.Unloaded += (_, _) => Countdowns.Ticked -= Upd; Upd();
    }
    /// Texte : un chemin d'image par ligne.
    static void Photo(Item it, FrameworkElement c, ContentControl body, StackPanel extra)
    {
        int k = 0; var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) }; var pic = new Border { CornerRadius = new(12) };
        string[] L() => (it.Text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        void Pick() { var d = new Microsoft.Win32.OpenFileDialog { Title = "Photos à afficher", Filter = UI.ImgFilter, Multiselect = true }; if (d.ShowDialog() != true) return; it.Text = string.Join("\n", d.FileNames.Take(200)); Store.SaveLater(); k = 0; Show(); Desk.Changed(); }
        void Show()
        {
            var l = L(); if (l.Length == 0) { body.Content = Empty("Affiche une photo, ou plusieurs qui défilent.", "Choisir", Pick); return; } body.Content = pic; var p = l[k++ % l.Length];
            System.Threading.Tasks.Task.Run(() => ArtLayer.Decode(p, 420)).ContinueWith(x => body.Dispatcher.BeginInvoke(() => { if (x.Result == null) { if (l.Length == 1) body.Content = Empty("Photo introuvable.", "Choisir", Pick); return; } pic.Background = new ImageBrush(x.Result) { Stretch = Stretch.UniformToFill }; pic.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(.2, 1, TimeSpan.FromMilliseconds(400))); }));
        }
        extra.Children.Add(Icon("\uE70F", 12, Pick, "Choisir les photos")); t.Tick += (_, _) => { if (!Desk.Of(c).Asleep && L().Length > 1) Show(); }; c.Loaded += (_, _) => t.Start(); c.Unloaded += (_, _) => t.Stop(); Show();
    }
    static void Power(ContentControl body)
    {
        static void Run(string args) { try { Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), args) { UseShellExecute = false, CreateNoWindow = true })?.Dispose(); } catch (Exception e) { MessageBox.Show(e.Message, "BureauPlus"); } }
        static void Sure(string q, Action a) { if (MessageBox.Show(q, "BureauPlus", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes) a(); }
        var g = new UniformGrid { Rows = 1 }; void B(string glyph, string n, Action a) { var i = Look.Glyph(glyph, 20, Brushes.White); i.HorizontalAlignment = HorizontalAlignment.Center; var t = T(n, 11.5, false, Soft); t.Margin = new(0, 6, 0, 0); t.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(Flat(new StackPanel { Children = { i, t } }, a, n, 3)); }
        B("\uE72E", "Verrouiller", () => Native.LockWorkStation()); B("\uE708", "Veille", () => Sure("Mettre le PC en veille ?", () => WF.Application.SetSuspendState(WF.PowerState.Suspend, false, false)));
        B("\uE777", "Redémarrer", () => Sure("Redémarrer le PC maintenant ?", () => Run("/r /t 0"))); B("\uE7E8", "Éteindre", () => Sure("Éteindre le PC maintenant ?", () => Run("/s /t 0"))); body.Content = g;
    }
}
