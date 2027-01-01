using System.Text.Json;
namespace BureauPlus;

/// Petits contrôles réutilisés par les réglages et les boîtes de dialogue.
public static class UI
{
    public static readonly string[] Swatches = { "#FFFFFF", "#C9CED6", "#7A8699", "#2B2D31", "#000000", "#FF5C5C", "#F2784B", "#F2B134", "#FFE58A", "#8BD450", "#27AE60", "#1FB5A8", "#4FD8E0", "#2D9CDB", "#4A7DE8", "#7C5CFF", "#C04DFF", "#E84A8A", "#FFC9DE", "#B9D4FF", "#CFF5E7" };
    public static TextBlock H(string s) => new() { Text = s, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new(0, 18, 0, 8) };
    public static TextBlock Note(string s) => new() { Text = s, TextWrapping = TextWrapping.Wrap, Opacity = .7, Margin = new(0, 0, 0, 10) };
    public static FrameworkElement Row(string label, FrameworkElement c)
    {
        var g = new Grid { Margin = new(0, 5, 0, 5), MinHeight = 32 };
        g.ColumnDefinitions.Add(new() { Width = new(190) }); g.ColumnDefinitions.Add(new());
        g.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 10, 0) });
        Grid.SetColumn(c, 1); c.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(c);
        System.Windows.Automation.AutomationProperties.SetName(c, label); return g;
    }
    public static FrameworkElement Slide(string label, double min, double max, double v, Action<double> set, string unit = "", double mul = 1, double step = 1)
    {
        var d = new DockPanel(); string F(double x) => Math.Round(x * mul, step * mul < 1 ? 1 : 0) + unit;
        var t = new TextBlock { Text = F(v), Width = 58, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(t, Dock.Right); d.Children.Add(t);
        var s = new Slider { Minimum = min, Maximum = max, Value = v, TickFrequency = step, IsSnapToTickEnabled = true, SmallChange = step, LargeChange = step * 5 };
        System.Windows.Automation.AutomationProperties.SetName(s, label);
        s.ValueChanged += (_, e) => { t.Text = F(e.NewValue); set(e.NewValue); }; d.Children.Add(s);
        return Row(label, d);
    }
    public static FrameworkElement Choice(string label, string v, Action<string> set, params string[] opts)
    {
        var c = new ComboBox { ItemsSource = opts, SelectedItem = v, MinWidth = 200, HorizontalAlignment = HorizontalAlignment.Left };
        c.SelectionChanged += (_, _) => { if (c.SelectedItem is string s) set(s); }; return Row(label, c);
    }
    public static FrameworkElement FontPick(string label, string v, Action<string> set)
    {
        var c = new ComboBox { Width = 260, HorizontalAlignment = HorizontalAlignment.Left, ItemsSource = Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(x => x).ToList(), SelectedItem = v };
        c.SelectionChanged += (_, _) => { if (c.SelectedItem is string s) set(s); }; return Row(label, c);
    }
    public static CheckBox Toggle(string label, bool v, Action<bool> set)
    {
        var c = new CheckBox { Content = label, IsChecked = v, Margin = new(0, 5, 0, 5) };
        c.Click += (_, _) => set(c.IsChecked == true); return c;
    }
    public static Button Btn(string label, Action a, bool main = false)
    {
        var b = new Button { Content = label, Margin = new(0, 0, 8, 8), Padding = new(14, 7, 14, 7) };
        if (main) { b.Background = Look.B("#5B7CFA"); b.Foreground = Brushes.White; }
        b.Click += (_, _) => a(); return b;
    }
    public static WrapPanel Bar(params UIElement[] c) { var w = new WrapPanel { Margin = new(0, 4, 0, 4) }; foreach (var x in c) w.Children.Add(x); return w; }

    /// Choix de couleur : pastilles, code hexadécimal, transparence et sélecteur Windows.
    public static FrameworkElement ColorPick(string label, string v, Action<string> set, bool none = false)
    {
        var cur = v; var chip = new Border { Width = 34, Height = 22, CornerRadius = new(5), BorderThickness = new(1), BorderBrush = Look.B("#66888888") };
        void Paint() => chip.Background = string.IsNullOrEmpty(cur) ? Brushes.Transparent : Look.B(cur);
        Paint();
        var txt = new TextBlock { Text = string.IsNullOrEmpty(cur) ? "Celle du thème" : cur, VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 0, 0, 0) };
        var sp = new StackPanel { Orientation = Orientation.Horizontal }; sp.Children.Add(chip); sp.Children.Add(txt);
        var b = new Button { Content = sp, Padding = new(8, 5, 12, 5), HorizontalAlignment = HorizontalAlignment.Left };
        void Set(string s) { cur = s; Paint(); txt.Text = string.IsNullOrEmpty(s) ? "Celle du thème" : s; set(s); }
        b.Click += (_, _) =>
        {
            var pop = new Popup { PlacementTarget = b, StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Bottom };
            var st = new StackPanel { Width = 270 }; var w = new WrapPanel();
            var hex = new TextBox { Text = cur ?? "", Margin = new(0, 8, 0, 6) };
            foreach (var s in Swatches)
            {
                var c = new Border { Width = 29, Height = 26, CornerRadius = new(6), Margin = new(4), Background = Look.B(s), BorderBrush = Look.B("#55888888"), BorderThickness = new(1), Cursor = Cursors.Hand, ToolTip = s };
                c.MouseLeftButtonUp += (_, _) => { Set(s); pop.IsOpen = false; }; w.Children.Add(c);
            }
            hex.TextChanged += (_, _) => { if (System.Text.RegularExpressions.Regex.IsMatch(hex.Text.Trim(), "^#([0-9a-fA-F]{6}|[0-9a-fA-F]{8})$")) Set(hex.Text.Trim()); };
            st.Children.Add(w); st.Children.Add(hex);
            var bar = Bar(Btn("Autre couleur…", () =>
            {
                pop.IsOpen = false; var c0 = Look.C(cur ?? "#FFFFFF"); using var dlg = new WF.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(c0.R, c0.G, c0.B) };
                if (dlg.ShowDialog() == WF.DialogResult.OK) Set(Look.Hex(Color.FromArgb(c0.A, dlg.Color.R, dlg.Color.G, dlg.Color.B)));
            }));
            if (none) bar.Children.Add(Btn("Aucune", () => { pop.IsOpen = false; Set(null); }));
            st.Children.Add(bar);
            pop.Child = new Border { Background = Look.B("#2B2B2F"), BorderBrush = Look.B("#55888888"), BorderThickness = new(1), CornerRadius = new(10), Padding = new(12), Child = st, Margin = new(0, 4, 0, 0) };
            TextElement(pop.Child); pop.IsOpen = true;
        };
        return Row(label, b);
    }
    static void TextElement(DependencyObject o) => System.Windows.Documents.TextElement.SetForeground(o, Brushes.White);

    public const string ImgFilter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.ico|Tous les fichiers|*.*";
    public static string PickFile(string title, string filter)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = filter }; return d.ShowDialog() == true ? d.FileName : null;
    }
}

public partial class SettingsWindow : Window
{
    static Theme T => Store.T; static Config Cfg => Store.Cfg;
    /// Un thème reçu ne doit pas faire contacter un serveur (\\serveur\image) : Windows y enverrait des identifiants.
    public static string Local(string p) => p != null && p.Length > 2 && char.IsAsciiLetter(p[0]) && p[1] == ':' ? p : null;
    readonly ListBox nav = new() { Width = 190, BorderThickness = new(0), Padding = new(8), Background = Brushes.Transparent };
    readonly ScrollViewer view = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new(26, 10, 26, 24) };
    StackPanel p; bool? withWall;

    public SettingsWindow()
    {
        Title = "BureauPlus – Personnalisation"; Width = 890; Height = 680; MinWidth = 640; MinHeight = 420; WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Look.B("#1F1F23"); Foreground = Brushes.White;
        var names = new[] { ("\uE790", "Embellir"), ("\uE91B", "Fond"), ("\uE71D", "Icônes"), ("\uE8D2", "Texte"), ("\uF168", "Groupes"), ("\uE8A9", "Disposition"), ("\uE74E", "Mes bureaux"), ("\uE90E", "Barre du bas"), ("\uE71D", "Widgets") };
        foreach (var (g, n) in names)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(2, 5, 2, 5) };
            s.Children.Add(new TextBlock { Text = g, FontFamily = Look.Glyphs, FontSize = 16, Width = 30, VerticalAlignment = VerticalAlignment.Center }); s.Children.Add(new TextBlock { Text = n, FontSize = 14 });
            var li = new ListBoxItem { Content = s }; System.Windows.Automation.AutomationProperties.SetName(li, n); nav.Items.Add(li);
        }
        nav.SelectionChanged += (_, _) => { Reload(); view.ScrollToTop(); };
        var d = new DockPanel(); DockPanel.SetDock(nav, Dock.Left); d.Children.Add(nav); d.Children.Add(view); Content = d;
        KeyDown += (_, e) => { if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && e.OriginalSource is not TextBox) Desk.Main.Undo(); };
    }
    public void Go(int i) { if (nav.SelectedIndex == i) Reload(); else nav.SelectedIndex = i; }

    /// Modifie le thème : annulable, appliqué immédiatement.
    void Set(Action a, bool reload = false) { Store.PushUndo(true); a(); Desk.Main.RefreshSoon(); if (reload) Dispatcher.BeginInvoke(Reload); }
    void Add(params UIElement[] c) { foreach (var x in c) p.Children.Add(x); }

    public void Reload()
    {
        p = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, Width = 616 }; view.Content = p;
        Add(new TextBlock { Text = new[] { "Embellir", "Fond d'écran", "Icônes", "Texte", "Groupes", "Disposition", "Mes bureaux", "Barre du bas", "Widgets" }[Math.Max(0, nav.SelectedIndex)], FontSize = 26, FontWeight = FontWeights.SemiBold, Margin = new(0, 6, 0, 6) });
        new Action[] { Beautify, Wall, IconsPage, TextPage, Groups, Layout_, Profiles, DockPage, WidgetsPage }[Math.Max(0, nav.SelectedIndex)]();
    }

    // ---------- Embellir ----------
    void ApplyTheme(Theme n)
    {
        Store.PushUndo(); n = n.Clone(); if (withWall == false) n.KeepWallpaperOf(T); Cfg.Theme = n; Desk.Main.RefreshSoon(); Dispatcher.BeginInvoke(Reload);
    }
    void Beautify()
    {
        withWall ??= T.WpMode is not ("Image" or "Vidéo" or "Diaporama");
        Add(UI.Note("Un clic habille tout le bureau : icônes, dossiers virtuels, zones et texte."));
        Add(UI.Toggle("Changer aussi le fond d'écran", withWall.Value, v => withWall = v));
        var w = new WrapPanel { Margin = new(0, 6, 0, 0) }; var samples = Cfg.Items.Where(i => i.IsDisk && !i.Missing).Take(3).ToList();
        foreach (var (name, desc, t) in Presets.All)
        {
            var card = new StackPanel { Width = 172 };
            var icons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            foreach (var s in samples) { var a = Look.Art(new Item { Path = s.Path }, 38, t); a.Margin = new(6, 0, 6, 0); icons.Children.Add(a); }
            Brush bg = t.WpMode == "Couleur" ? Look.B(t.Bg1) : t.WpMode == "Dégradé" ? Look.Grad(Look.C(t.Bg1), Look.C(t.Bg2), t.BgAngle) : Look.GlassBmp != null ? new ImageBrush(Look.GlassBmp) { Stretch = Stretch.UniformToFill } : Look.B("#3B4A6B");
            card.Children.Add(new Border { Height = 84, CornerRadius = new(8), Background = bg, Child = icons });
            card.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, Margin = new(4, 7, 4, 0) }); card.Children.Add(new TextBlock { Text = desc, FontSize = 11, Opacity = .7, TextWrapping = TextWrapping.Wrap, Margin = new(4, 1, 4, 2), Height = 32 });
            var b = new Button { Content = card, Padding = new(6), Margin = new(0, 0, 10, 10) }; System.Windows.Automation.AutomationProperties.SetName(b, "Thème " + name); b.Click += (_, _) => ApplyTheme(t); w.Children.Add(b);
        }
        Add(w, UI.Bar(UI.Btn("Surprends-moi", () => ApplyTheme(Presets.Surprise(T))), UI.Btn("Accorder aux couleurs du fond", () => Set(() => Presets.MatchWallpaper(T), true)), UI.Btn("Annuler (Ctrl+Z)", () => Desk.Main.Undo())));

        Add(UI.H("Ranger automatiquement"), UI.Note("Regroupe les icônes seules par catégorie : jeux, applications, documents… Les groupes sont virtuels, aucun fichier n'est déplacé."));
        bool sym = false, col = true;
        Add(UI.Toggle("Une couleur par catégorie", col, v => col = v), UI.Toggle("Un symbole à la place de l'aperçu des icônes", sym, v => sym = v));
        void Auto(string mode)
        {
            Store.PushUndo(); int n = Organizer.AutoGroup(mode, sym, col); Desk.Main.Commit();
            if (n == 0) MessageBox.Show("Rien à regrouper : il faut au moins deux icônes seules d'une même catégorie.", "BureauPlus");
        }
        Add(UI.Bar(UI.Btn("Ranger en dossiers", () => Auto("Dossier"), true), UI.Btn("Ranger en zones", () => Auto("Zone")),
            UI.Btn("Tout dissocier", () => { Store.PushUndo(); foreach (var g in Cfg.Items.Where(i => i.IsGroup).ToList()) Organizer.Dissolve(g); Organizer.Arrange(); Desk.Main.Commit(); })));
    }

    // ---------- Fond ----------
    void Wall()
    {
        Add(UI.Choice("Type", T.WpMode, v => Set(() => T.WpMode = v, true), "Fond Windows", "Image", "Diaporama", "Vidéo", "Dégradé", "Couleur"));
        FrameworkElement Current(string s) => UI.Note(string.IsNullOrEmpty(s) ? "Rien de choisi pour l'instant." : s);
        if (T.WpMode is "Image" or "Vidéo")
        {
            bool vid = T.WpMode == "Vidéo";
            Add(UI.Bar(UI.Btn(vid ? "Choisir une vidéo…" : "Choisir une image…", () => { var f = UI.PickFile("Fond d'écran", vid ? "Vidéos|*.mp4;*.wmv;*.mov;*.avi;*.mkv;*.webm|Tous les fichiers|*.*" : UI.ImgFilter); if (f != null) Set(() => T.WpPath = f, true); }, true)), Current(T.WpPath));
            if (vid) Add(UI.Toggle("Mettre en pause quand une appli couvre l'écran", Cfg.PauseVideo, v => Set(() => Cfg.PauseVideo = v)));
        }
        if (T.WpMode == "Diaporama")
            Add(UI.Bar(UI.Btn("Choisir un dossier d'images…", () => { var d = new Microsoft.Win32.OpenFolderDialog { Title = "Dossier du diaporama" }; if (d.ShowDialog() == true) Set(() => T.WpFolder = d.FolderName, true); }, true)), Current(T.WpFolder),
                UI.Slide("Changer toutes les", 1, 120, T.WpMinutes, v => Set(() => T.WpMinutes = v), " min"));
        if (T.WpMode is "Dégradé" or "Couleur") Add(UI.ColorPick(T.WpMode == "Couleur" ? "Couleur" : "Première couleur", T.Bg1, v => Set(() => T.Bg1 = v)));
        if (T.WpMode == "Dégradé") Add(UI.ColorPick("Deuxième couleur", T.Bg2, v => Set(() => T.Bg2 = v)), UI.Slide("Angle", 0, 360, T.BgAngle, v => Set(() => T.BgAngle = v), "°", 1, 5));
        if (T.WpMode is not ("Dégradé" or "Couleur"))
            Add(UI.Choice("Ajustement", T.WpFit, v => Set(() => T.WpFit = v), "Remplir", "Ajuster", "Étirer"), UI.H("Effets"),
                UI.Slide("Flou", 0, 80, T.Blur, v => Set(() => T.Blur = v)), UI.Slide("Assombrir", 0, .9, T.Dim, v => Set(() => T.Dim = v), " %", 100, .01),
                UI.Slide("Teinte", 0, .9, T.Tint, v => Set(() => T.Tint = v), " %", 100, .01), UI.ColorPick("Couleur de teinte", T.TintColor, v => Set(() => T.TintColor = v)));
    }

    // ---------- Icônes ----------
    void IconsPage()
    {
        Add(UI.Slide("Taille", 28, 140, T.Size, v => Set(() => T.Size = v), " px", 1, 2), UI.Slide("Espace horizontal", 4, 120, T.GapX, v => Set(() => T.GapX = v), " px", 1, 2), UI.Slide("Espace vertical", 0, 80, T.GapY, v => Set(() => T.GapY = v), " px", 1, 2),
            UI.H("Plaque derrière l'icône"), UI.Choice("Style", T.Plate, v => Set(() => T.Plate = v, true), "Aucune", "Verre", "Couleur", "Dégradé", "Auto pastel", "Auto sombre"));
        if (T.Plate.StartsWith("Auto")) Add(UI.Note("La couleur de chaque plaque est tirée de l'icône elle-même."));
        Add(UI.Choice("Forme", T.Shape, v => Set(() => T.Shape = v), "Squircle", "Arrondi", "Cercle", "Carré", "Hexagone"));
        if (T.Plate is "Verre" or "Couleur" or "Dégradé") Add(UI.ColorPick("Couleur", T.Plate1, v => Set(() => T.Plate1 = v)));
        if (T.Plate == "Dégradé") Add(UI.ColorPick("Deuxième couleur", T.Plate2, v => Set(() => T.Plate2 = v)));
        if (T.Plate != "Aucune") Add(UI.Slide("Opacité", 0, 1, T.PlateOpacity, v => Set(() => T.PlateOpacity = v), " %", 100, .01), UI.Slide("Taille de l'icône dedans", .3, 1, T.IconRatio, v => Set(() => T.IconRatio = v), " %", 100, .02));
        Add(UI.Slide("Contour", 0, 6, T.Outline, v => Set(() => T.Outline = v), " px", 1, .5), UI.ColorPick("Couleur du contour", T.OutlineColor, v => Set(() => T.OutlineColor = v)),
            UI.H("Effets"), UI.Choice("Filtre", T.Filter, v => Set(() => T.Filter = v, true), "Aucun", "Noir et blanc", "Teinte"));
        if (T.Filter == "Teinte") Add(UI.ColorPick("Couleur du filtre", T.FilterColor, v => Set(() => T.FilterColor = v)));
        Add(UI.Slide("Ombre", 0, 1, T.Shadow, v => Set(() => T.Shadow = v), " %", 100, .05), UI.Slide("Lueur", 0, 1, T.Glow, v => Set(() => T.Glow = v), " %", 100, .05), UI.ColorPick("Couleur de la lueur", T.GlowColor, v => Set(() => T.GlowColor = v)),
            UI.Choice("Au survol", T.Hover, v => Set(() => T.Hover = v), "Aucun", "Zoom", "Rebond", "Élever", "Incliner"), UI.ColorPick("Couleur de sélection", T.Accent, v => Set(() => T.Accent = v)),
            UI.Note("Pour une seule icône : clic droit dessus, puis « Personnaliser… » (image, couleur, taille, nom)."));
    }
    void TextPage() => Add(UI.Choice("Afficher les noms", T.LabelMode, v => Set(() => T.LabelMode = v), "Toujours", "Survol", "Jamais"), UI.FontPick("Police", T.Font, v => Set(() => T.Font = v)),
        UI.Slide("Taille", 8, 26, T.FontSize, v => Set(() => T.FontSize = v), " px"), UI.ColorPick("Couleur", T.LabelColor, v => Set(() => T.LabelColor = v)),
        UI.Toggle("Gras", T.Bold, v => Set(() => T.Bold = v)), UI.Toggle("Ombre sous le texte", T.LabelShadow, v => Set(() => T.LabelShadow = v)));

    // ---------- Groupes ----------
    void Groups()
    {
        Add(UI.Note("Pour créer un groupe, glisse une icône sur une autre. Un groupe est soit un dossier qui s'ouvre, soit une zone toujours visible."),
            UI.ColorPick("Couleur", T.GroupColor, v => Set(() => T.GroupColor = v)), UI.Slide("Opacité", 0, 1, T.GroupOpacity, v => Set(() => T.GroupOpacity = v), " %", 100, .01), UI.Slide("Arrondi", 0, 40, T.GroupRadius, v => Set(() => T.GroupRadius = v), " px"),
            UI.Toggle("Effet verre dépoli", T.GroupGlass, v => Set(() => T.GroupGlass = v)), UI.ColorPick("Couleur du texte", T.GroupTextColor, v => Set(() => T.GroupTextColor = v)), UI.Choice("Aperçu dans le dossier", T.Preview, v => Set(() => T.Preview = v), "3 × 3", "2 × 2"));
        var gs = Cfg.Items.Where(i => i.IsGroup).ToList(); if (gs.Count == 0) return;
        Add(UI.H("Tes groupes")); foreach (var g in gs) Add(UI.Row($"{g.Label} ({Store.Children(g).Count()})", UI.Btn("Personnaliser…", () => { Dialogs.Customize(g); Reload(); })));
    }



    // ---------- Profils ----------
    void Profiles()
    {
        Add(UI.Note("Sauvegarde la forme complète du bureau (disposition, groupes, positions, thème) et remets-la en un clic. Quand tu en charges un autre, le bureau quitté est gardé automatiquement."),
            UI.Bar(UI.Btn("Sauvegarder le bureau actuel…", () => { if (Saves.Ask()) Reload(); }, true)));
        var w = new WrapPanel { Margin = new(0, 8, 0, 0) };
        foreach (var n in Saves.All())
        {
            var img = File.Exists(Saves.Image(n)) ? Look.Decode(Saves.Image(n), 0) : null;
            var s = new StackPanel { Width = 270 }; s.Children.Add(new Border { Height = 156, CornerRadius = new(8), Background = img == null ? Look.B("#33333A") : new ImageBrush(img) { Stretch = Stretch.UniformToFill } });
            s.Children.Add(new TextBlock { Text = n, FontWeight = FontWeights.SemiBold, Margin = new(4, 8, 4, 2), TextTrimming = TextTrimming.CharacterEllipsis });
            var load = new Button { Content = s, Padding = new(6), ToolTip = "Charger ce bureau" }; System.Windows.Automation.AutomationProperties.SetName(load, "Charger " + n); load.Click += (_, _) => Saves.Load(n);
            var card = new StackPanel { Width = 298, Margin = new(0, 0, 8, 14) }; card.Children.Add(load);
            card.Children.Add(UI.Bar(UI.Btn("Mettre à jour", () => { if (MessageBox.Show($"Remplacer « {n} » par le bureau actuel ?", "BureauPlus", MessageBoxButton.YesNo) == MessageBoxResult.Yes) { Saves.Save(n); Reload(); } }), UI.Btn("Renommer", () => { Saves.Rename(n); Reload(); }),
                UI.Btn("Suppr.", () => { if (MessageBox.Show($"Supprimer la sauvegarde « {n} » ?", "BureauPlus", MessageBoxButton.YesNo) == MessageBoxResult.Yes) { Saves.Delete(n); Reload(); } })));
            w.Children.Add(card);
        }
        Add(w, UI.H("Partager un thème"), UI.Note("Le thème ne contient que le style, pas tes icônes."), UI.Bar(
            UI.Btn("Exporter le thème…", () => { var d = new Microsoft.Win32.SaveFileDialog { FileName = "mon-theme.json", Filter = "Thème BureauPlus|*.json" }; if (d.ShowDialog() == true) File.WriteAllText(d.FileName, JsonSerializer.Serialize(T, Store.Json)); }),
            UI.Btn("Importer un thème…", () => { var f = UI.PickFile("Thème", "Thème BureauPlus|*.json"); if (f == null) return; try { var t = JsonSerializer.Deserialize<Theme>(File.ReadAllText(f)); if (t == null) return; t.WpPath = Local(t.WpPath); t.WpFolder = Local(t.WpFolder); Store.PushUndo(); Cfg.Theme = t; Desk.Main.RefreshSoon(); Reload(); } catch (Exception e) { MessageBox.Show(e.Message, "Thème illisible"); } })));
    }
}

public static class Dialogs
{
    static Window Win(string title, double w) => new() { Title = title, Width = w, SizeToContent = SizeToContent.Height, MaxHeight = 760, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = Look.B("#1F1F23"), Foreground = Brushes.White, ShowInTaskbar = false };

    public static string Ask(string title, string value)
    {
        var w = Win(title, 440); var t = new TextBox { Text = value, Margin = new(0, 0, 0, 14) }; System.Windows.Automation.AutomationProperties.SetName(t, title); string res = null;
        var ok = UI.Btn("OK", () => { res = t.Text; w.DialogResult = true; }, true); ok.IsDefault = true; var no = UI.Btn("Annuler", () => w.DialogResult = false); no.IsCancel = true;
        var s = new StackPanel { Margin = new(20) }; s.Children.Add(t); s.Children.Add(UI.Bar(ok, no)); w.Content = s;
        w.Loaded += (_, _) => { w.Activate(); t.Focus(); t.SelectAll(); }; w.ShowDialog(); return res;
    }

    static readonly string[] Symbols = "E7FC E8D6 E714 E8B9 E722 E8A5 E8B7 E774 E943 E715 E8BD EB51 E735 E8F1 E719 E713 E716 E821 E80F E896 E8EF E70F E753 E7BE EA80 E790 E71D E7B8 E8D4 E945".Split(' ').Select(x => ((char)Convert.ToInt32(x, 16)).ToString()).ToArray();

    public static void Customize(Item i)
    {
        var w = Win("Personnaliser – " + (i.IsWidget ? i.Kind == "clock" ? "Horloge" : "Note" : i.Label), 540); Store.PushUndo();
        void Ch(Action a) { a(); Desk.Main.RefreshSoon(); }
        void Build()
        {
            var s = new StackPanel { Margin = new(22, 14, 22, 18) }; w.Content = new ScrollViewer { Content = s, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            if (!i.IsWidget)
            {
                var t = new TextBox { Text = i.Label }; t.TextChanged += (_, _) => Ch(() => i.Name = t.Text.Trim() == "" ? null : t.Text); s.Children.Add(UI.Row("Nom affiché", t));
                if (i.IsGroup) s.Children.Add(UI.Choice("Présentation", i.Mode, v => Ch(() => { i.Mode = v; var p = new Point(i.X, i.Y); i.X = i.Y = -1; Organizer.Place(i, p); }), "Dossier", "Zone"));
                s.Children.Add(UI.Row("Image", UI.Bar(UI.Btn("Choisir…", () => { var f = UI.PickFile("Image de l'icône", UI.ImgFilter); if (f != null) { Ch(() => { i.IconPath = f; i.Symbol = null; }); Build(); } }), UI.Btn("Image d'origine", () => { Ch(() => { i.IconPath = null; i.Symbol = null; }); Build(); }))));
                if (!string.IsNullOrEmpty(i.IconPath)) s.Children.Add(UI.Note(i.IconPath));
                var g = new WrapPanel();
                foreach (var y in Symbols)
                {
                    var b = new Button { Content = new TextBlock { Text = y, FontFamily = Look.Glyphs, FontSize = 17 }, Width = 36, Height = 34, Padding = new(0), Margin = new(0, 0, 4, 4) };
                    if (y == i.Symbol) b.Background = Look.B("#5B7CFA"); b.Click += (_, _) => { Ch(() => { i.Symbol = i.Symbol == y ? null : y; i.IconPath = null; }); Build(); }; g.Children.Add(b);
                }
                s.Children.Add(UI.Row("Symbole", g));
            }
            if (i.IsGroup) s.Children.Add(UI.Row("Fond de section", UI.Bar(UI.Btn("Choisir…", () => { var f = UI.PickFile("Image de fond de la section", UI.ImgFilter); if (f != null) Ch(() => i.BgPath = f); }), UI.Btn("Affiches des jeux", () => Ch(() => i.BgPath = null)))));
            if (i.IsWidget) s.Children.Add(UI.FontPick("Police", string.IsNullOrEmpty(i.Font) ? "Segoe UI" : i.Font, v => Ch(() => i.Font = v)));
            s.Children.Add(UI.ColorPick("Couleur", i.Color, v => Ch(() => i.Color = v), true));
            s.Children.Add(UI.Slide("Taille", i.IsWidget ? .4 : .5, i.IsWidget ? 3 : 2, i.Scale, v => Ch(() => i.Scale = v), " %", 100, .05));
            s.Children.Add(UI.Bar(UI.Btn("Terminé", w.Close, true)));
        }
        Build(); w.Loaded += (_, _) => w.Activate(); w.ShowDialog();
    }
}
