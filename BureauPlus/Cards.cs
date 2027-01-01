using System.Globalization;
using System.Text.Json;
namespace BureauPlus;

/// Contenu des widgets.
public static partial class Cards
{
    public static readonly (string kind, string name, string glyph, double h)[] Kinds =
    {
        ("clock", "Horloge", "\uE823", 0), ("note", "Note", "\uE70B", 0), ("media", "Musique", "\uE8D6", 158), ("weather", "Météo", "\uE706", 206), ("github", "GitHub", "\uE943", 330), ("agenda", "Agenda", "\uE787", 400),
        ("steam", "Derniers jeux", "\uE7FC", 292), ("system", "Système", "\uE9D9", 208), ("todo", "À faire", "\uE73A", 250), ("countdown", "Compte à rebours", "\uE787", 128), ("news", "Actualités", "\uE8A1", 320), ("volume", "Volume", "\uE767", 230), ("epic", "Jeux gratuits Epic", "\uE8EC", 270), ("deals", "Promos Steam", "\uE8C7", 300), ("players", "Joueurs en ligne", "\uE716", 236),
        ("lucky", "À quoi je joue ?", "\uE9CE", 210), ("timer", "Minuteur", "\uE916", 172), ("photo", "Cadre photo", "\uEB9F", 250), ("power", "Alimentation", "\uE7E8", 118)
    };
    public const double W = 320; static readonly CultureInfo Fr = new("fr-FR"); static readonly Brush Soft = Look.B("#A8FFFFFF"), Line = Look.B("#1EFFFFFF");
    public static string NameOf(string kind) => Kinds.FirstOrDefault(k => k.kind == kind).name ?? "Widget";
    static Brush Accent => Look.B(Store.T.Accent);

    public static TextBlock T(string s, double size = 13, bool bold = false, Brush b = null) => new() { Text = s, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = b ?? Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    static readonly ControlTemplate Plain = MakePlain();
    static ControlTemplate MakePlain()
    {
        var b = new FrameworkElementFactory(typeof(Border)) { Name = "b" }; b.SetValue(Border.CornerRadiusProperty, new CornerRadius(8)); b.SetValue(Border.BackgroundProperty, Brushes.Transparent); b.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty)); b.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var t = new ControlTemplate(typeof(Button)) { VisualTree = b }; var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BackgroundProperty, Look.B("#22FFFFFF"), "b")); t.Triggers.Add(h); t.Seal(); return t;
    }
    /// Bouton sans décor, surligné au survol.
    public static Button Flat(object content, Action a, string name, double pad = 6)
    {
        var b = new Button { Content = content, Template = Plain, Padding = new(pad), Cursor = Cursors.Hand, Focusable = false, HorizontalAlignment = HorizontalAlignment.Stretch, ToolTip = name }; System.Windows.Automation.AutomationProperties.SetName(b, name); b.Click += (_, _) => a(); return b;
    }
    static Button Icon(string glyph, double size, Action a, string name) => Flat(Look.Glyph(glyph, size, Brushes.White), a, name);
    static DockPanel Row(UIElement right, UIElement main) { var d = new DockPanel(); if (right != null) { DockPanel.SetDock(right, Dock.Right); d.Children.Add(right); } d.Children.Add(main); return d; }
    static FrameworkElement Empty(string s, string button = null, Action a = null)
    {
        var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(6, 10, 6, 10) }; var t = T(s, 12.5, false, Soft); t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Center; p.Children.Add(t);
        if (button != null) { var b = Flat(T(button, 12.5, true, Accent), a, button); b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new(0, 6, 0, 0); p.Children.Add(b); } return p;
    }
    static void Connect() => App.OpenSettings(8);
    static ScrollViewer Scroll(UIElement e) => new() { Content = e, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };

    public static FrameworkElement Build(Item it)
    {
        var k = Kinds.First(x => x.kind == it.Kind); var body = new ContentControl { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch }; var extra = new StackPanel { Orientation = Orientation.Horizontal };
        var tint = Look.C(string.IsNullOrEmpty(it.Color) ? Store.T.Accent : it.Color); var head = Row(extra, new StackPanel { Orientation = Orientation.Horizontal, Children = { Look.Glyph(k.glyph, 14, Look.B(Look.Mix(tint, Colors.White, .3))), Named(k.name) } }); head.Margin = new(0, 0, 0, 8); head.Height = 26;
        var all = new DockPanel(); DockPanel.SetDock(head, Dock.Top); all.Children.Add(head); all.Children.Add(body);
        var card = new Border { Width = W, Height = k.h, CornerRadius = new(18), Padding = new(16, 11, 16, 14), Background = Look.Grad(Look.A(Look.Mix(tint, Color.FromRgb(22, 21, 34), .82), .95), Look.A(Color.FromRgb(18, 17, 27), .95), 70), BorderBrush = Look.B("#2CFFFFFF"), BorderThickness = new(1), Child = all };
        switch (it.Kind)
        {
            case "media": Media(card, body, head); break; case "weather": Weather(card, body); break; case "github": Git(card, body, extra); break; case "agenda": Agenda(card, body, extra); break; case "steam": SteamCard(card, body); break;
            case "system": Sys(card, body); break; case "todo": Todo(it, body, extra); break; case "countdown": Countdown(it, body, extra); break; case "news": News(card, body, extra); break;
            case "volume": Volume(card, body); break; case "epic": Epic(card, body); break; case "deals": Deals(card, body); break; case "players": Players(card, body); break; case "lucky": Lucky(body); break;
            case "timer": Minuter(it, card, body); break; case "photo": Photo(it, card, body, extra); break; case "power": Power(body); break;
        }
        return card;
    }
    static TextBlock Named(string s) { var t = T(s, 12.5, true, Soft); t.Margin = new(8, 0, 0, 0); return t; }

    static void Media(FrameworkElement c, ContentControl body, FrameworkElement head)
    {
        var f = Feeds.Media; var art = new Border { Width = 82, Height = 82, CornerRadius = new(12), Background = Line, Margin = new(0, 0, 14, 0) }; var title = T("", 15, true); var artist = T("", 12.5, false, Soft); var play = Look.Glyph("\uE768", 18, Brushes.White); var fill = new Border { Height = 3, CornerRadius = new(1.5), Background = Accent, HorizontalAlignment = HorizontalAlignment.Left };
        var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(-6, 2, 0, 0), Children = { Icon("\uE892", 14, () => f.Do("prev"), "Précédent"), Flat(play, () => f.Do("play"), "Lecture / pause"), Icon("\uE893", 14, () => f.Do("next"), "Suivant"), Icon("\uE8A7", 14, f.Open, "Ouvrir l'application") } };
        var bar = new Grid { Height = 15, Background = Brushes.Transparent, Children = { new Border { Height = 3, CornerRadius = new(1.5), Background = Line }, fill } }; Button seek = null; seek = Flat(bar, () => f.Seek(Mouse.GetPosition(bar).X / Math.Max(1, bar.ActualWidth)), "Avancer ou reculer dans le morceau", 0); var at = T("", 11, false, Soft); at.HorizontalAlignment = HorizontalAlignment.Right;
        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Children = { title, artist, btns, seek, at } }; DockPanel.SetDock(art, Dock.Left); var d = new DockPanel { VerticalAlignment = VerticalAlignment.Top, Children = { art, right } };
        head.Visibility = Visibility.Collapsed; body.Margin = new(0, 14, 0, 0);
        f.Attach(c, () => { if (f.Track == null) { body.Content = Empty(f.Error ?? "Rien en cours. Lance Spotify, Deezer ou une vidéo."); return; } body.Content = d; title.Text = f.Track; artist.Text = string.IsNullOrEmpty(f.Artist) ? f.App : f.Artist + "  ·  " + f.App; play.Text = f.Playing ? "\uE769" : "\uE768"; art.Background = f.Art == null ? Line : new ImageBrush(f.Art) { Stretch = Stretch.UniformToFill }; fill.Width = 190 * f.Progress; at.Text = f.Length <= 0 ? "" : $"{Min(f.Progress * f.Length)} / {Min(f.Length)}"; }); static string Min(double s) => $"{(int)s / 60}:{(int)s % 60:00}";
    }
    static void Weather(FrameworkElement c, ContentControl body)
    {
        var f = Feeds.Weather; f.Attach(c, () =>
        {
            if (f.Temp == null) { body.Content = Empty(f.Error ?? "Chargement…", string.IsNullOrEmpty(Links.City) ? "Choisir ma ville" : null, Connect); return; }
            var (ic, tx) = WeatherFeed.Sky(f.Code, f.Night); var now = new DockPanel { Height = 62 }; var i = T(ic, 42); i.FontFamily = new("Segoe UI Emoji"); i.Margin = new(0, 0, 14, 0); DockPanel.SetDock(i, Dock.Left); var g = T(Math.Round(f.Temp.Value) + "°", 40); g.FontWeight = FontWeights.Light; DockPanel.SetDock(g, Dock.Right); now.Children.Add(i); now.Children.Add(g); now.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { T(tx, 14, true), T(Links.City + "  ·  vent " + Math.Round(f.Wind) + " km/h", 12, false, Soft) } });
            var days = new UniformGrid { Rows = 1, Margin = new(0, 8, 0, 0) }; foreach (var d in f.Days) { var e = T(WeatherFeed.Sky(d.Code).icon, 18); e.FontFamily = new("Segoe UI Emoji"); var s = new StackPanel { Children = { T(d.Date.Date == DateTime.Today ? "auj." : d.Date.ToString("ddd", Fr), 11.5, false, Soft), e, T($"{Math.Round(d.Max)}° / {Math.Round(d.Min)}°", 11.5) } }; foreach (FrameworkElement x in s.Children) x.HorizontalAlignment = HorizontalAlignment.Center; days.Children.Add(s); }
            body.Content = new StackPanel { Children = { now, days } };
        });
    }
    static void Git(FrameworkElement c, ContentControl body, StackPanel extra)
    {
        var f = Feeds.Git; extra.Children.Add(Icon("\uE72C", 13, f.Refresh, "Actualiser")); f.Attach(c, () =>
        {
            if (!GitFeed.Ready) { body.Content = Empty("Vois tes pull requests et celles qui attendent ta relecture.", "Connecter GitHub", Connect); return; }
            if (f.Login == null) { body.Content = Empty(f.Error ?? "Chargement…", f.Error == null ? null : "Réglages", Connect); return; }
            var s = new StackPanel(); void Part(string n, List<GitFeed.Pull> l)
            {
                var h = T($"{n}  {l.Count}", 11.5, true, Soft); h.Margin = new(0, s.Children.Count == 0 ? 0 : 10, 0, 2); s.Children.Add(h); if (l.Count == 0) s.Children.Add(T("Rien pour l'instant", 12.5, false, Soft));
                foreach (var p in l)
                {
                    var dot = new Ellipse { Width = 9, Height = 9, Margin = new(0, 0, 9, 0), Fill = Look.B(p.Checks switch { "SUCCESS" => "#3FB950", "FAILURE" or "ERROR" => "#F85149", "PENDING" or "EXPECTED" => "#D29922", _ => "#6E7681" }) }; DockPanel.SetDock(dot, Dock.Left);
                    var state = p.Draft ? "brouillon" : p.Review switch { "APPROVED" => "approuvée", "CHANGES_REQUESTED" => "à modifier", "REVIEW_REQUIRED" => "à relire", _ => null };
                    var b = Flat(new DockPanel { Children = { dot, new StackPanel { Children = { T(p.Title, 13), T($"{p.Repo} #{p.Number}" + (state == null ? "" : "  ·  " + state), 11.5, false, Soft) } } } }, () => Net.Open(p.Url), p.Title, 5); b.Margin = new(-5, 0, 0, 0); s.Children.Add(b);
                }
            }
            Part("À RELIRE", f.Reviews); Part("MES PULL REQUESTS", f.Mine); if (f.Error != null) s.Children.Add(T(f.Error, 11.5, false, Soft)); body.Content = Scroll(s);
        });
    }
    static void Agenda(FrameworkElement c, ContentControl body, StackPanel extra)
    {
        var f = Feeds.Agenda; int off = 0; void Draw()
        {
            var first = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(off); var g = new UniformGrid { Columns = 7 }; foreach (var d in "LMMJVSD") { var h = T(d.ToString(), 11, true, Soft); h.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(h); }
            var busy = f.Next.Select(e => e.Start.Date).ToHashSet(); int lead = ((int)first.DayOfWeek + 6) % 7; for (int k = 0; k < lead; k++) g.Children.Add(new Border());
            for (int d = 1; d <= DateTime.DaysInMonth(first.Year, first.Month); d++) { var day = first.AddDays(d - 1); bool now = day == DateTime.Today; var t = T(d.ToString(), 12, now); t.HorizontalAlignment = HorizontalAlignment.Center; var cell = new Grid { Height = 25, Children = { new Border { Width = 25, CornerRadius = new(13), Background = now ? Accent : Brushes.Transparent }, t } }; if (busy.Contains(day)) cell.Children.Add(new Ellipse { Width = 4, Height = 4, Fill = now ? Brushes.White : Accent, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 0, 1) }); g.Children.Add(cell); }
            var m = T(char.ToUpper(first.ToString("MMMM yyyy", Fr)[0]) + first.ToString("MMMM yyyy", Fr)[1..], 13.5, true); m.Margin = new(0, 0, 0, 6); var s = new DockPanel(); foreach (var x in new UIElement[] { m, g }) { DockPanel.SetDock(x, Dock.Top); s.Children.Add(x); }
            var l = new StackPanel { Margin = new(0, 8, 0, 0) }; if (!Secrets.Has("ical")) l.Children.Add(Empty("Ajoute ton agenda Google, Outlook ou iCloud.", "Connecter", Connect)); else if (f.Error != null) l.Children.Add(Empty(f.Error)); else if (f.Next.Count == 0) l.Children.Add(Empty("Rien de prévu."));
            else foreach (var e in f.Next.Where(e => e.AllDay || e.Start > DateTime.Now.AddMinutes(-30)).Take(12)) { var w = T(e.Start.Date == DateTime.Today ? e.AllDay ? "auj." : e.Start.ToString("HH:mm") : e.Start.ToString("ddd d", Fr), 12, true, Accent); w.Width = 56; DockPanel.SetDock(w, Dock.Left); l.Children.Add(new DockPanel { Margin = new(0, 3, 0, 3), Children = { w, T(e.Title + (e.AllDay || e.Start.Date == DateTime.Today ? "" : "  " + e.Start.ToString("HH:mm")), 12.5) } }); }
            s.Children.Add(Scroll(l)); body.Content = s;
        }
        extra.Children.Add(Icon("\uE76B", 11, () => { off--; Draw(); }, "Mois précédent")); extra.Children.Add(Icon("\uE76C", 11, () => { off++; Draw(); }, "Mois suivant")); f.Attach(c, Draw);
    }
    static void SteamCard(FrameworkElement c, ContentControl body)
    {
        var f = Feeds.Steam; f.Attach(c, () =>
        {
            if (Steam.Recent.Count == 0) { body.Content = Empty(f.Error ?? "Aucun jeu Steam lancé récemment."); return; } var s = new StackPanel();
            foreach (var g in Steam.Recent.Take(5)) { var h = T(Steam.Hours(g.Minutes), 12.5, true, Accent); DockPanel.SetDock(h, Dock.Right); var b = Flat(new DockPanel { Children = { h, new StackPanel { Children = { T(g.Name, 13), T(Steam.Ago(g.Last), 11.5, false, Soft) } } } }, () => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("steam://rungameid/" + g.Id) { UseShellExecute = true })?.Dispose(); } catch { } }, "Lancer " + g.Name); b.Margin = new(-6, 0, -6, 0); s.Children.Add(b); }
            body.Content = Scroll(s);
        });
    }
    static void Sys(FrameworkElement c, ContentControl body)
    {
        var f = Feeds.System; var s = new StackPanel(); (TextBlock, Border) Bar(string n) { var v = T("", 12, false, Soft); var fill = new Border { Height = 5, CornerRadius = new(2.5), Background = Accent, HorizontalAlignment = HorizontalAlignment.Left }; s.Children.Add(Row(v, T(n, 12.5))); s.Children.Add(new Grid { Margin = new(0, 4, 0, 9), Children = { new Border { Height = 5, CornerRadius = new(2.5), Background = Line }, fill } }); return (v, fill); }
        var cpu = Bar("Processeur"); var ram = Bar("Mémoire"); var disk = Bar("Disque"); var foot = T("", 12, false, Soft); s.Children.Add(foot); body.Content = s; void Set((TextBlock t, Border b) x, double v, string text) { x.t.Text = text; x.b.Width = 286 * Math.Clamp(v, 0, 1); x.b.Background = v > .9 ? Look.B("#F2784B") : Accent; }
        f.Attach(c, () => { Set(cpu, f.Cpu, $"{f.Cpu:P0}"); Set(ram, f.Ram, $"{f.RamUsed:n1} / {f.RamTotal:n0} Go"); Set(disk, f.Disk, $"{f.DiskFree:n0} Go libres"); foot.Text = $"↓ {(f.Down > 1e6 ? $"{f.Down / 1e6:n1} Mo/s" : $"{f.Down / 1e3:n0} ko/s")}" + (f.Battery == null ? "" : $"     Batterie {f.Battery} %{(f.Charging ? " (secteur)" : "")}"); });
    }
    class Task_ { public string T { get; set; } public bool D { get; set; } }
    static void Todo(Item it, ContentControl body, StackPanel extra)
    {
        List<Task_> l; try { l = JsonSerializer.Deserialize<List<Task_>>(it.Text ?? "[]") ?? new(); } catch (JsonException) { l = new(); }
        void Save() { it.Text = JsonSerializer.Serialize(l); Store.SaveLater(); Draw(); Desk.Changed(); }
        void Draw()
        {
            var s = new StackPanel(); foreach (var x in l.OrderBy(x => x.D).ToList())
            {
                var t = T(x.T, 13, false, x.D ? Soft : null); t.TextWrapping = TextWrapping.Wrap; if (x.D) t.TextDecorations = TextDecorations.Strikethrough; var g = Look.Glyph(x.D ? "\uE73D" : "\uE739", 15, x.D ? Soft : Accent); g.Margin = new(0, 0, 10, 0); DockPanel.SetDock(g, Dock.Left);
                var b = Flat(new DockPanel { Children = { g, t } }, () => { x.D = !x.D; Save(); }, x.T, 5); var del = Icon("\uE711", 10, () => { l.Remove(x); Save(); }, "Supprimer"); var r = Row(del, b); r.Margin = new(-5, 0, -5, 0); s.Children.Add(r);
            }
            body.Content = l.Count == 0 ? Empty("Rien à faire. Profite !", "Ajouter", New) : Scroll(s);
        }
        void New() { var n = Dialogs.Ask("Nouvelle tâche", ""); if (string.IsNullOrWhiteSpace(n)) return; l.Add(new() { T = n.Trim() }); Save(); }
        extra.Children.Add(Icon("\uE710", 13, New, "Ajouter une tâche")); Draw();
    }
    static void Countdown(Item it, ContentControl body, StackPanel extra)
    {
        // Texte : "aaaa-mm-jj|titre"
        void Edit()
        {
            var p = (it.Text ?? "|").Split('|', 2); var n = Dialogs.Ask("Quel événement ?", p.Length > 1 ? p[1] : ""); if (string.IsNullOrWhiteSpace(n)) return; var d = Dialogs.Ask("Date (jj/mm/aaaa)", DateTime.TryParse(p[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out var o) ? o.ToString("dd/MM/yyyy") : DateTime.Today.AddDays(30).ToString("dd/MM/yyyy"));
            if (d == null) return; if (!DateTime.TryParseExact(d.Trim(), new[] { "d/M/yyyy", "d/M/yy" }, Fr, DateTimeStyles.None, out var at)) { MessageBox.Show("Date attendue sous la forme 24/12/2027.", "BureauPlus"); return; } it.Text = at.ToString("yyyy-MM-dd") + "|" + n.Trim(); Store.SaveLater(); Draw();
        }
        void Draw()
        {
            var p = (it.Text ?? "").Split('|', 2); if (p.Length < 2 || !DateTime.TryParse(p[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)) { body.Content = Empty("Sortie de jeu, vacances, anniversaire…", "Choisir une date", Edit); return; }
            int n = (at.Date - DateTime.Today).Days; var big = T(n > 0 ? "J-" + n : n == 0 ? "C'est aujourd'hui !" : "Passé", n == 0 ? 22 : 34, true); body.Content = new DockPanel { Children = { Dk(big), new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(16, 0, 0, 0), Children = { T(p[1], 14, true), T(at.ToString("dddd d MMMM yyyy", Fr), 12, false, Soft) } } } };
        }
        static UIElement Dk(UIElement e) { DockPanel.SetDock(e, Dock.Left); return e; }
        extra.Children.Add(Icon("\uE70F", 12, Edit, "Modifier")); Draw();
    }
    static void News(FrameworkElement c, ContentControl body, StackPanel extra)
    {
        var f = Feeds.News; extra.Children.Add(Icon("\uE72C", 13, f.Refresh, "Actualiser")); f.Attach(c, () =>
        {
            if (f.Items.Count == 0) { body.Content = Empty(f.Error ?? "Chargement…", string.IsNullOrEmpty(Links.FeedUrl) ? "Ajouter un flux" : null, Connect); return; } var s = new StackPanel(); if (f.Source != null) s.Children.Add(T(f.Source.ToUpperInvariant(), 11, true, Soft));
            foreach (var e in f.Items) { var t = T(e.Title, 12.5); t.TextWrapping = TextWrapping.Wrap; t.MaxHeight = 36; var p = new StackPanel { Children = { t } }; if (e.At != null) p.Children.Add(T(e.At.Value.Date == DateTime.Today ? e.At.Value.ToString("HH:mm") : e.At.Value.ToString("d MMM", Fr), 11, false, Soft)); var b = Flat(p, () => Net.Open(e.Url), e.Title, 5); b.Margin = new(-5, 1, 0, 1); s.Children.Add(b); }
            body.Content = Scroll(s);
        });
    }
}

/// Panneau latéral qui rassemble les widgets dans les affichages autres que « Libre ».
public class WidgetPanel : Node
{
    public const double Wide = Cards.W + 44; public readonly TranslateTransform Slide = new(); readonly List<Widget> ws = new(); readonly List<Host> hosts = new(); readonly StackPanel list = new(); readonly ScrollViewer view; public double Offset => view.VerticalOffset; public void Tick() { foreach (var w in ws) w.Tick(); }
    public WidgetPanel(double h, List<Item> items, Action<Button> add, double at = 0)
    {
        Width = Wide; Height = h; Background = Look.B("#F20E0D16"); RenderTransform = Slide; Children.Add(new Border { Width = 1, HorizontalAlignment = HorizontalAlignment.Left, Background = Look.B("#30FFFFFF") });
        var s = new StackPanel { Margin = new(18, 16, 0, 16), Width = Cards.W, HorizontalAlignment = HorizontalAlignment.Left }; var plus = Cards.Flat(Look.Glyph("\uE710", 15, Brushes.White), () => { }, "Ajouter un widget"); plus.Click += (_, _) => add(plus); DockPanel.SetDock(plus, Dock.Right);
        s.Children.Add(new DockPanel { Margin = new(4, 0, 0, 10), Children = { plus, Cards.T("Widgets", 20, true) } });
        foreach (var i in items) { var w = new Widget(i); ws.Add(w); var x = new Host(w); hosts.Add(x); list.Children.Add(x); } s.Children.Add(list);
        if (items.Count == 0) { var t = Cards.T("Aucun widget pour l'instant. Clique sur + pour en ajouter : musique, météo, GitHub, agenda, derniers jeux…", 13, false, Look.B("#A8FFFFFF")); t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); }
        var all = new ScrollViewer { Content = s, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; view = all; Children.Add(all); if (at > 0) all.ScrollToVerticalOffset(at); edge.Tick += (_, _) => Edge(); Unloaded += (_, _) => edge.Stop();
        // La molette marche partout dans le panneau : la liste survolée défile, puis le panneau prend le relais quand elle est au bout.
        PreviewMouseWheel += (_, e) =>
        {
            var v = all; for (var d = e.OriginalSource as DependencyObject; d != null && d != all && d != this; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d)) if (d is ScrollViewer x && (e.Delta > 0 ? x.VerticalOffset > 0 : x.VerticalOffset < x.ScrollableHeight - .5)) { v = x; break; }
            if (held != null) v = all; v.ScrollToVerticalOffset(v.VerticalOffset - e.Delta * .8); e.Handled = true; if (held != null) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => { if (held != null) Drag(last); });
        };
    }

    // ---------- Ranger et supprimer ----------
    /// Un widget du panneau, avec sa croix de suppression qui apparaît au survol.
    class Host : Grid
    {
        public readonly Widget W; public readonly TranslateTransform Shift = new(); public readonly ScaleTransform Zoom = new(1, 1); public double Goal;
        public Host(Widget w)
        {
            W = w; Margin = new(0, 0, 0, 12); Background = Brushes.Transparent; RenderTransformOrigin = new(.5, .5); RenderTransform = new TransformGroup { Children = { Zoom, Shift } };
            Children.Add(new Viewbox { Child = w, StretchDirection = StretchDirection.DownOnly, MaxWidth = Cards.W, HorizontalAlignment = HorizontalAlignment.Left });
            var x = Cards.Flat(new Border { Width = 24, Height = 24, CornerRadius = new(12), Background = Look.B("#F03A3846"), BorderBrush = Look.B("#50FFFFFF"), BorderThickness = new(1), Child = new TextBlock { Text = "\uE711", FontFamily = Look.Glyph("", 1, Brushes.White).FontFamily, FontSize = 9, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }, () => Desk.I.RemoveWidget(w.It), "Supprimer ce widget", 0);
            x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; x.Margin = new(0, -7, -9, 0); x.Visibility = Visibility.Collapsed; Children.Add(x);
            MouseEnter += (_, _) => { if (!Store.Cfg.Locked) x.Visibility = Visibility.Visible; }; MouseLeave += (_, _) => x.Visibility = Visibility.Collapsed;
        }
        public double Top => VisualTreeHelper.GetOffset(this).Y; public double Tall => ActualHeight + 12;
    }
    Host held; int from, to; double grab; Point last; readonly DispatcherTimer edge = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
    public void Grab(Widget w, Point p)
    {
        held = hosts.FirstOrDefault(x => x.W == w); if (held == null) return; from = to = hosts.IndexOf(held); grab = TranslatePoint(p, list).Y - held.Top; SetZIndex(held, 5); held.Opacity = .92; Board.Boost(400);
        held.Zoom.BeginAnimation(ScaleTransform.ScaleXProperty, Board.Anim(1.03, 140)); held.Zoom.BeginAnimation(ScaleTransform.ScaleYProperty, Board.Anim(1.03, 140)); edge.Start();
    }
    /// Le widget suit la souris ; les autres s'écartent pour montrer où il va tomber.
    public void Drag(Point p)
    {
        if (held == null) return; last = p; double y = Math.Clamp(TranslatePoint(p, list).Y - grab, -20, Math.Max(0, list.ActualHeight - held.Tall + 20)); held.Shift.Y = y - held.Top; int k = from;
        for (int i = from + 1; i < hosts.Count; i++) if (y + held.ActualHeight > hosts[i].Top + hosts[i].ActualHeight / 2) k = i;
        for (int i = from - 1; i >= 0; i--) if (y < hosts[i].Top + hosts[i].ActualHeight / 2) k = i;
        if (k == to) return; to = k; Board.Boost(300);
        for (int i = 0; i < hosts.Count; i++)
        {
            if (i == from) continue; double g = i > from && i <= to ? -held.Tall : i < from && i >= to ? held.Tall : 0; if (g == hosts[i].Goal) continue;
            hosts[i].Goal = g; hosts[i].Shift.BeginAnimation(TranslateTransform.YProperty, Board.Anim(g, 170));
        }
    }
    /// Près du haut ou du bas, le panneau défile tout seul.
    void Edge()
    {
        if (held == null) { edge.Stop(); return; } double v = last.Y < 70 ? last.Y - 70 : last.Y > Height - 70 ? last.Y - Height + 70 : 0; if (v == 0 || last == default) return;
        double was = view.VerticalOffset; view.ScrollToVerticalOffset(was + Math.Clamp(v, -70, 70) * .22); view.UpdateLayout(); if (view.VerticalOffset != was) Drag(last);
    }
    /// Renvoie le nouvel ordre, ou null si rien n'a bougé.
    public List<Item> Drop(bool keep)
    {
        if (held == null) return null; var h = held; held = null; edge.Stop(); bool moved = keep && to != from; h.Opacity = 1; h.Zoom.BeginAnimation(ScaleTransform.ScaleXProperty, Board.Anim(1, 180)); h.Zoom.BeginAnimation(ScaleTransform.ScaleYProperty, Board.Anim(1, 180));
        Settle(() => { if (moved) { hosts.Remove(h); hosts.Insert(to, h); list.Children.Remove(h); list.Children.Insert(to, h); } }); last = default; return moved ? hosts.Select(x => x.W.It).ToList() : null;
    }
    public bool Remove(Item it) { var h = hosts.FirstOrDefault(x => x.W.It == it); if (h == null || hosts.Count == 1) return false; ws.Remove(h.W); Settle(() => { hosts.Remove(h); list.Children.Remove(h); }); return true; }
    /// Change la liste, puis fait glisser chaque widget de son ancienne place vers la nouvelle.
    void Settle(Action change)
    {
        var was = hosts.ToDictionary(x => x, x => x.Top + x.Shift.Y); change(); list.UpdateLayout(); Board.Boost(350);
        foreach (var x in hosts) { x.Goal = 0; double d = was[x] - x.Top; x.Shift.BeginAnimation(TranslateTransform.YProperty, null); x.Shift.Y = 0; if (Math.Abs(d) > .5) x.Shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(d, 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = Board.Out }); var z = x; if (GetZIndex(x) > 0) Dispatcher.InvokeAsync(async () => { await System.Threading.Tasks.Task.Delay(220); if (held != z) SetZIndex(z, 0); }); }
    }
}

/// Particules discrètes par-dessus l'affichage : 30 images/s, en pause dès que le bureau est caché ou le PC chargé.
public class Ambience : FrameworkElement
{
    struct Dot { public double X, Y, R, V, P, A; } readonly Dot[] dots; readonly string kind; readonly DispatcherTimer t = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(33) }; readonly Brush[] tones; double time; long last;
    public static readonly string[] Kinds = { "Aucune", "Poussière d'étoiles", "Neige", "Bulles", "Braises" };
    public Ambience(string k, double w, double h)
    {
        kind = k; Width = w; Height = h; IsHitTestVisible = false; var r = new Random(7); dots = Enumerable.Range(0, k == "Bulles" ? 22 : 46).Select(_ => new Dot { X = r.NextDouble() * w, Y = r.NextDouble() * h, R = k == "Bulles" ? 6 + r.NextDouble() * 22 : 1 + r.NextDouble() * 2.2, V = .4 + r.NextDouble(), P = r.NextDouble() * 6.28, A = r.NextDouble() }).ToArray();
        var c = k == "Braises" ? Color.FromRgb(255, 150, 70) : k == "Bulles" ? Look.C(Store.T.Accent) : Colors.White; tones = Enumerable.Range(1, 8).Select(i => (Brush)Look.B(Look.A(c, i / 8.0 * (k == "Bulles" ? .16 : .75)))).ToArray();
        t.Tick += (_, _) => { var dk = Desk.Of(this); if (dk.Asleep || dk.Saving) { last = 0; return; } long n = Environment.TickCount64; double dt = last == 0 ? .033 : Math.Min(.1, (n - last) / 1000.0); last = n; time += dt; Step(dt); InvalidateVisual(); }; Loaded += (_, _) => t.Start(); Unloaded += (_, _) => t.Stop();
    }
    void Step(double dt)
    {
        int up = kind == "Neige" ? 1 : -1; double sp = kind switch { "Neige" => 34, "Bulles" => 22, "Braises" => 40, _ => 6 };
        for (int i = 0; i < dots.Length; i++) { ref var d = ref dots[i]; d.Y += up * sp * d.V * dt; d.X += Math.Sin(time * .7 + d.P) * 9 * dt; if (d.Y > Height + 30) d.Y = -30; else if (d.Y < -30) d.Y = Height + 30; }
    }
    protected override void OnRender(DrawingContext dc) { foreach (var d in dots) { double a = kind is "Neige" or "Bulles" ? .35 + d.A * .65 : .5 + .5 * Math.Sin(time * (1 + d.V) + d.P); dc.DrawEllipse(tones[Math.Clamp((int)(a * 7.99), 0, 7)], null, new(d.X, d.Y), d.R, d.R); } }
}
