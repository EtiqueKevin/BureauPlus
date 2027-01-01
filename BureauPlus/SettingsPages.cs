namespace BureauPlus;

/// Pages « Disposition », « Barre du bas » et « Widgets ».
public partial class SettingsWindow
{
    void Layout_()
    {
        void Arr(string s) { Store.PushUndo(); Organizer.Arrange(s); Desk.Main.Commit(); }
        var pick = new WrapPanel { Margin = new(0, 6, 0, 6) };
        foreach (var (id, name, _) in Board.Layouts)
        {
            bool on = Cfg.Layout == id; var b = new Button { Width = 190, Height = 128, Margin = new(0, 0, 10, 10), Padding = new(8), BorderThickness = new(on ? 2 : 1), BorderBrush = Look.B(on ? "#5B7CFA" : "#30FFFFFF"), Background = Look.B(on ? "#305B7CFA" : "#14FFFFFF"), Content = new StackPanel { Children = { Sketch(id), new TextBlock { Text = name, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 8, 0, 0), FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal } } } };
            System.Windows.Automation.AutomationProperties.SetName(b, name); b.Click += (_, _) => Desk.Main.SetLayout(id); pick.Children.Add(b);
        }
        Add(pick, UI.H("Écrans"), UI.Choice("Afficher BureauPlus sur", Cfg.Screens, v => Set(() => Cfg.Screens = v, true), Desk.ScreenModes));
        if (WF.Screen.AllScreens.Length < 2) Add(UI.Note("Un seul écran est branché pour l'instant : le réglage s'appliquera dès qu'il y en aura un autre."));
        else if (Cfg.Screens == Desk.ScreenModes[1]) Add(UI.Note("Chaque écran a son propre groupe ouvert et son propre panneau de widgets ; les icônes, le thème et la barre sont les mêmes partout. Consomme plus de mémoire."));
        if (Board.On)
        {
            Add(UI.Note("Clic sur un groupe pour l'ouvrir, sur une icône pour la lancer. Les flèches du clavier passent d'un groupe à l'autre, la molette aussi selon l'affichage. Clic droit sur un groupe : le déplacer, le renommer ou changer son image."), UI.H("Présentation"));
            if (Cfg.Layout == "Sections") Add(UI.Choice("Titre", Cfg.TitleTop ? "En haut" : "Au-dessus des icônes", v => Set(() => Cfg.TitleTop = v == "En haut"), "En haut", "Au-dessus des icônes"), UI.Choice("Position des icônes", Cfg.IconAnchor, v => Set(() => Cfg.IconAnchor = v), "Haut", "Centre", "Bas"));
            if (Cfg.Layout != "Console") Add(UI.Choice("Rangement des icônes", Cfg.IconStyle, v => Set(() => Cfg.IconStyle = v), "Grille", "Liste", "Quinconce"));
            Add(UI.Toggle("Faire défiler les illustrations", Cfg.LiveArt, v => Set(() => Cfg.LiveArt = v)));
        }
        Add(UI.Choice("Ambiance animée", Cfg.Ambience, v => Set(() => Cfg.Ambience = v), Ambience.Kinds), UI.Note("S'arrête seule quand une appli couvre l'écran, sur batterie ou quand le PC est très chargé."));
        if (Board.On)
        {
            Add(UI.H("Groupes")); var gs = Board.Groups; void Act(Action a) { a(); Reload(); }
            foreach (var g in gs)
            {
                Button B(string t, Action a, bool on) { var b = UI.Btn(t, () => Act(a)); b.IsEnabled = on; return b; }
                Add(UI.Row($"{g.Label} ({Store.Children(g).Count()})", UI.Bar(B("◀", () => Desk.Main.ShiftSection(g, -1), g != gs[0]), B("▶", () => Desk.Main.ShiftSection(g, 1), g != gs[^1]), B("Retirer", () => Desk.Main.RemoveSection(g), Desk.CanRemove(g)))));
            }
            if (gs.Count < Board.Max) Add(UI.Bar(UI.Btn("Nouveau groupe…", () => Act(Desk.Main.NewSection))));
        }
        else Add(UI.H("Rangement"), UI.Choice("Sens du rangement", Cfg.Direction, v => { Store.PushUndo(); Cfg.Direction = v; Organizer.Arrange(); Desk.Main.Commit(); }, "Colonnes à gauche", "Colonnes à droite", "Lignes en haut", "Dock en bas", "Au centre"),
            UI.Bar(UI.Btn("Ranger par nom", () => Arr("Nom")), UI.Btn("Par type", () => Arr("Type")), UI.Btn("Par date", () => Arr("Date"))), UI.Toggle("Aligner sur la grille", Cfg.Snap, v => Set(() => Cfg.Snap = v)), UI.Toggle("Ouvrir en un seul clic", Cfg.SingleClick, v => Set(() => Cfg.SingleClick = v)));
        Add(UI.Toggle("Verrouiller la disposition", Cfg.Locked, v => Set(() => Cfg.Locked = v)),
            UI.H("Démarrage"), UI.Toggle("Lancer BureauPlus avec Windows", AutoStart.Enabled, v => { var er = AutoStart.Set(v); if (er != null) { MessageBox.Show(er, "Lancement avec Windows"); Dispatcher.BeginInvoke(Reload); } }), UI.H("Raccourcis"),
            UI.Note("Ctrl+Alt+B : afficher ou masquer BureauPlus\nCtrl+Z : annuler   ·   Ctrl+G : regrouper la sélection\nCtrl+1 à 9 : charger un bureau sauvegardé   ·   Flèches : changer de groupe\nF2 : renommer   ·   F5 : actualiser   ·   Suppr : mettre à la corbeille"));
    }
    /// Petit schéma de chaque affichage.
    static Canvas Sketch(string id)
    {
        var c = new Canvas { Width = 150, Height = 78, ClipToBounds = true, Background = Look.B("#50000000") }; string[] t = { "#5B7CFA", "#E84A6F", "#F2B134", "#1FB5A8", "#C04DFF" };
        void R(double x, double y, double w, double h, int k, double r = 3) { var q = new Rectangle { Width = w, Height = h, RadiusX = r, RadiusY = r, Fill = Look.B(t[k % 5]) }; Canvas.SetLeft(q, x); Canvas.SetTop(q, y); c.Children.Add(q); }
        void P(int k, params double[] v) { var q = new Polygon { Fill = Look.B(t[k % 5]) }; for (int i = 0; i < v.Length; i += 2) q.Points.Add(new(v[i], v[i + 1])); c.Children.Add(q); }
        switch (id)
        {
            case "Libre": R(8, 8, 52, 30, 0); R(8, 44, 52, 26, 3); R(68, 8, 40, 40, 1); for (int k = 0; k < 6; k++) R(116 + k % 2 * 15, 8 + k / 2 * 16, 10, 10, 2 + k); break;
            case "Sections": for (int k = 0; k < 5; k++) P(k, k * 30 + 5, 0, k * 30 + 33, 0, k * 30 + 25, 78, k * 30 - 3, 78); break;
            case "Horizontal": for (int k = 0; k < 4; k++) P(k, 0, k * 20 + 3, 150, k * 20 - 3, 150, k * 20 + 15, 0, k * 20 + 21); break;
            case "Carrousel": P(0, 6, 20, 26, 24, 26, 56, 6, 60); P(1, 30, 14, 54, 20, 54, 60, 30, 66); P(3, 144, 20, 124, 24, 124, 56, 144, 60); P(4, 120, 14, 96, 20, 96, 60, 120, 66); R(54, 8, 42, 60, 2); break;
            case "Console": for (int k = 0; k < 4; k++) R(40 + k * 18, 6, 14, 4, k, 2); R(10, 30, 50, 6, 0); for (int k = 0; k < 6; k++) R(10 + k * 23, 44, 19, 27, k); break;
            default: R(4, 4, 60, 33, 0, 6); R(68, 4, 34, 33, 1, 6); R(106, 4, 40, 33, 2, 6); R(4, 41, 38, 33, 3, 6); R(46, 41, 100, 33, 4, 6); break;
        }
        return c;
    }

    void DockPage()
    {
        if (!Board.On) Add(UI.Note("La barre apparaît dans tous les affichages sauf « Libre »."));
        Add(UI.Choice("Style", Cfg.DockStyle, v => Set(() => Cfg.DockStyle = v), DockBar.Styles), UI.Choice("Position", Cfg.DockTop ? "En haut" : "En bas", v => Set(() => Cfg.DockTop = v == "En haut"), "En bas", "En haut"),
            UI.Slide("Taille", 30, 72, Cfg.DockSize, v => Set(() => Cfg.DockSize = v), " px", 1, 2), UI.Toggle("Grossir les icônes au passage de la souris", Cfg.DockWave, v => Set(() => Cfg.DockWave = v)), UI.H("Éléments affichés"));
        foreach (var m in DockBar.AllModules) Add(UI.Toggle(m, Cfg.DockModules.Contains(m), v => Set(() => { Cfg.DockModules.Remove(m); if (v) Cfg.DockModules.Add(m); })));
        Add(UI.Note("Musique n'apparaît que lorsqu'un morceau est en cours. GitHub affiche « à relire · mes pull requests »."), UI.H("Raccourcis"), UI.Note(DockBar.Pinned.Count == 0 ? "Aucun raccourci. Glisse une icône sur la barre, ou clic droit sur la barre > Choisir les raccourcis." : string.Join("   ·   ", DockBar.Pinned.Select(i => i.Label))));
    }

    void WidgetsPage()
    {
        Add(UI.Note(Board.On ? "Les widgets s'ouvrent avec le bouton de la barre, ou restent affichés à droite. Les notes se posent directement sur le bureau." : "En affichage « Libre », les widgets se posent où tu veux sur le bureau."));
        var w = new WrapPanel { Margin = new(0, 4, 0, 4) }; foreach (var k in Cards.Kinds) { var ad = UI.Btn((Desk.Has(k.kind) ? "✓ " : "+ ") + k.name, () => { Desk.Main.AddWidget(k.kind, new(80, 80)); Reload(); }); ad.IsEnabled = !Desk.Has(k.kind); if (!ad.IsEnabled) ad.Opacity = .45; w.Children.Add(ad); } Add(w, UI.Toggle("Garder le panneau affiché à droite", Cfg.PanelPinned, v => Set(() => Cfg.PanelPinned = v)));
        var have = Organizer.Roots.Where(i => i.IsWidget).ToList(); if (have.Count > 0) Add(UI.H("Tes widgets")); foreach (var i in have) Add(UI.Row(Cards.NameOf(i.Kind), UI.Bar(UI.Btn("Personnaliser…", () => Dialogs.Customize(i)), UI.Btn("Supprimer", () => { Store.PushUndo(); Cfg.Items.Remove(Store.Find(i.Id)); Desk.Main.Commit(); Reload(); }))));

        Add(UI.H("Connexions"), UI.Note("Tout reste sur ce PC. Jeton et liens privés sont chiffrés par Windows pour ton compte et ne sont jamais copiés dans les bureaux sauvegardés."));
        var status = UI.Note(""); TextBox Box(string v, string name) { var t = new TextBox { Text = v ?? "", Width = 270 }; System.Windows.Automation.AutomationProperties.SetName(t, name); return t; } PasswordBox Hidden(string name) { var t = new PasswordBox { Width = 270 }; System.Windows.Automation.AutomationProperties.SetName(t, name); return t; }
        void Say(string s) => status.Text = s;

        // GitHub
        if (Secrets.Has("github")) Add(UI.Row("GitHub", UI.Bar(new TextBlock { Text = "Jeton enregistré", VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 14, 8) }, UI.Btn("Déconnecter", () => { Secrets.Set("github", null); Feeds.Git.Login = null; Feeds.Git.Refresh(); Reload(); }))));
        else
        {
            var tk = Hidden("Jeton GitHub"); var us = Box(Links.GitHubUser, "Nom d'utilisateur GitHub");
            Add(UI.Row("Jeton GitHub", UI.Bar(tk, UI.Btn("Enregistrer", () => { if (tk.Password.Trim() == "") return; Secrets.Set("github", tk.Password); tk.Clear(); Feeds.Git.Refresh(); Reload(); }), UI.Btn("Créer un jeton…", () => Net.Open("https://github.com/settings/personal-access-tokens/new")))),
                UI.Note("Droits conseillés, en lecture seule : Pull requests et Commit statuses (et Checks si la case est proposée), sur les dépôts de ton choix. Sans accès à l'état des tests, la pastille reste grise."),
                UI.Row("Ou juste ton pseudo", UI.Bar(us, UI.Btn("Enregistrer", () => { var s = us.Text.Trim(); if (s != "" && !GitFeed.ValidUser(s)) { Say("Ce nom d'utilisateur GitHub n'est pas valide."); return; } Secrets.Set("github-user", s); Feeds.Git.Login = null; Feeds.Git.Refresh(); Say(s == "" ? "GitHub retiré." : "Pseudo enregistré : seules les pull requests publiques seront visibles."); }))));
        }
        // Agenda
        if (Secrets.Has("ical")) Add(UI.Row("Agenda", UI.Bar(new TextBlock { Text = "Lien enregistré", VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 14, 8) }, UI.Btn("Retirer", () => { Secrets.Set("ical", null); Feeds.Agenda.Refresh(); Reload(); }))));
        else
        {
            var ic = Hidden("Lien iCal"); Add(UI.Row("Agenda (lien iCal)", UI.Bar(ic, UI.Btn("Enregistrer", () => { var u = ic.Password.Trim().Replace("webcal://", "https://"); if (!Net.IsHttps(u)) { Say("Il faut un lien commençant par https:// ou webcal://."); return; } Secrets.Set("ical", u); Feeds.Agenda.Refresh(); Reload(); }))),
                UI.Note("Google Agenda : Paramètres > ton agenda > « Adresse secrète au format iCal ». Outlook et iCloud proposent aussi un lien de partage."));
        }
        // Météo et actualités
        var city = Box(Links.City, "Ville"); Add(UI.Row("Ville (météo)", UI.Bar(city, UI.Btn("Enregistrer", async () =>
        {
            var q = city.Text.Trim(); if (q == "") { Secrets.Set("city", null); Feeds.Weather.Refresh(); Say("Météo retirée."); return; } Say("Recherche…");
            try { var r = await WeatherFeed.Find(q.Split(',')[0]); if (r == null) { Say("Ville introuvable."); return; } Links.Place(r.Value.name, r.Value.lat, r.Value.lon); city.Text = r.Value.name; Say("Météo réglée sur " + r.Value.name + "."); Feeds.Weather.Refresh(); } catch (Exception) { Say("Recherche impossible : vérifie ta connexion."); }
        }))));
        var rss = Box(Links.FeedUrl, "Flux RSS"); Add(UI.Row("Flux RSS (actualités)", UI.Bar(rss, UI.Btn("Enregistrer", () => { var u = rss.Text.Trim(); if (u != "" && !Net.IsHttps(u)) { Say("Il faut une adresse commençant par https://."); return; } Secrets.Set("rss", u); Feeds.News.Refresh(); Say(u == "" ? "Flux retiré." : "Flux enregistré."); }))),
            status, UI.Note("Musique (Spotify, Deezer, navigateur), jeux Steam et système : rien à connecter, tout est lu sur ce PC.\nMétéo : Open-Meteo.com (CC BY 4.0), qui ne reçoit que les coordonnées arrondies de la ville."));
    }
}
