namespace BureauPlus;

/// Placement sur la grille et regroupement automatique.
public static class Organizer
{
    static Config Cfg => Store.Cfg;
    static Theme T => Store.T;
    public const double Margin = 14, Header = 36;
    public static Size Area { get => Desk.I?.Area ?? new(1200, 700); set => Desk.I.Area = value; }
    public static double LabelH => T.LabelMode == "Jamais" ? 0 : T.FontSize * 2.75 + 6;
    public static double CellW => Math.Max(T.Size + T.GapX, 48);
    public static double CellH => T.Size + 10 + LabelH + T.GapY;

    public static Rect RectOf(Item i) =>
        i.IsZone ? new(i.X, i.Y, i.W, i.Collapsed ? Header : i.H)
        : i.IsWidget ? new(i.X, i.Y, Math.Max(20, i.W), Math.Max(20, i.H))
        : new(i.X, i.Y, CellW, CellH);
    public static IEnumerable<Item> Roots => Cfg.Items.Where(i => i.Parent == null && !i.Hidden && !i.Missing);

    static bool Free(Rect r, IEnumerable<Rect> taken)
    {
        r.Inflate(-2, -2);
        return !taken.Any(t => t.IntersectsWith(r));
    }

    public static IEnumerable<Point> Cells(string dir)
    {
        int nx = Math.Max(1, (int)((Area.Width - 2 * Margin) / CellW)), ny = Math.Max(1, (int)((Area.Height - 2 * Margin) / CellH));
        var all = from x in Enumerable.Range(0, nx) from y in Enumerable.Range(0, ny) select (x, y);
        double cx = (nx - 1) / 2.0, cy = (ny - 1) / 2.0;
        all = dir switch
        {
            "Colonnes à droite" => all.OrderBy(c => -c.x).ThenBy(c => c.y),
            "Lignes en haut" => all.OrderBy(c => c.y).ThenBy(c => c.x),
            "Dock en bas" => all.OrderBy(c => -c.y).ThenBy(c => Math.Abs(c.x - cx)),
            "Au centre" => all.OrderBy(c => Math.Max(Math.Abs(c.x - cx) * .7, Math.Abs(c.y - cy))).ThenBy(c => c.y).ThenBy(c => c.x),
            _ => all.OrderBy(c => c.x).ThenBy(c => c.y)
        };
        return all.Select(c => new Point(Margin + c.x * CellW, Margin + c.y * CellH));
    }

    /// Cherche une place libre ; près d'un point donné si fourni.
    public static void Place(Item it, Point? near = null)
    {
        var taken = Roots.Where(i => i != it && i.X >= 0).Select(RectOf).ToList();
        var size = RectOf(it).Size;
        var cells = Cells(Cfg.Direction);
        if (near is Point n) cells = cells.OrderBy(c => (c - n).Length);
        foreach (var c in cells)
        {
            if (c.X + size.Width > Area.Width || c.Y + size.Height > Area.Height) continue;
            if (Free(new Rect(c, size), taken)) { it.X = c.X; it.Y = c.Y; return; }
        }
        // Pas de case assez grande : on cherche plus finement, hors grille.
        bool Scan(List<Rect> busy)
        {
            var from = near ?? new Point(Margin, Margin); var best = new Point(-1, -1); double dist = double.MaxValue;
            for (double y = 4; y + size.Height <= Area.Height; y += 16) for (double x = 4; x + size.Width <= Area.Width; x += 16)
            {
                double d = (new Point(x, y) - from).Length;
                if (d < dist && Free(new Rect(new Point(x, y), size), busy)) { dist = d; best = new(x, y); }
            }
            if (best.X < 0) return false;
            it.X = best.X; it.Y = best.Y; return true;
        }
        if (Scan(taken)) return;
        // Une zone est prioritaire sur les icônes seules : elles se décalent.
        if (it.IsZone && Scan(Roots.Where(i => i != it && i.X >= 0 && (i.IsZone || i.IsWidget)).Select(RectOf).ToList())) { PushAway(it); return; }
        // Bureau plein : on empile en cascade dans le coin, chaque icône reste visible et attrapable.
        for (int k = 0; k < 200; k++)
        {
            it.X = Math.Max(0, Area.Width - size.Width - Margin - k % 20 * 22); it.Y = Math.Min(Margin + k % 20 * 22 + k / 20 * 60, Math.Max(0, Area.Height - size.Height));
            if (!Roots.Any(i => i != it && Math.Abs(i.X - it.X) < 10 && Math.Abs(i.Y - it.Y) < 10)) return;
        }
    }

    /// Les icônes recouvertes par une zone se décalent toutes seules.
    public static void PushAway(Item z)
    {
        var r = RectOf(z); r.Inflate(-3, -3);
        var hit = Roots.Where(i => i != z && !i.IsZone && !i.IsWidget && i.X >= 0 && RectOf(i).IntersectsWith(r)).ToList();
        foreach (var i in hit) { var p = new Point(i.X, i.Y); i.X = i.Y = -1; Place(i, p); }
    }

    static int Rank(Item i) => i.IsZone ? 0 : i.IsSystem ? 1 : i.IsGroup ? 2 : i.IsDisk && Directory.Exists(i.Path) ? 3 : 4;
    public static void Arrange(string sort = "Nom")
    {
        var list = Roots.Where(i => !i.IsWidget).ToList();
        foreach (var i in list) i.X = i.Y = -1;
        IEnumerable<Item> o = list.OrderBy(Rank);
        o = sort switch
        {
            "Type" => list.OrderBy(Rank).ThenBy(i => Category(i)).ThenBy(i => i.Label),
            "Date" => list.OrderBy(Rank).ThenByDescending(i => i.IsDisk ? File.GetLastWriteTime(i.Path) : DateTime.MaxValue),
            _ => list.OrderBy(Rank).ThenBy(i => i.Label, StringComparer.CurrentCultureIgnoreCase)
        };
        foreach (var i in o.ToList()) Place(i);
        Rebase();
    }

    // Quand la taille des icônes change, on conserve la colonne et la ligne de chacun,
    // en repartant toujours de la dernière disposition choisie par l'utilisateur.
    static Dictionary<string, Point> basePos; static double baseW, baseH;
    public static void Rebase() { basePos = null; Cfg.GridW = CellW; Cfg.GridH = CellH; }
    public static void Regrid()
    {
        if (Cfg.GridW <= 0) { Rebase(); return; }
        if (Math.Abs(Cfg.GridW - CellW) < .01 && Math.Abs(Cfg.GridH - CellH) < .01) return;
        var roots = Roots.Where(i => !i.IsWidget && !i.IsZone && i.X >= 0).ToList();
        if (basePos == null) { basePos = roots.ToDictionary(i => i.Id, i => new Point(i.X, i.Y)); baseW = Cfg.GridW; baseH = Cfg.GridH; }
        foreach (var i in roots) i.X = i.Y = -1;
        var later = new List<(Item, Point)>();
        foreach (var i in roots)
        {
            var b = basePos.TryGetValue(i.Id, out var q) ? q : new Point(Margin, Margin);
            var p = new Point(Margin + (b.X - Margin) / baseW * CellW, Margin + (b.Y - Margin) / baseH * CellH);
            var r = new Rect(p, new Size(CellW, CellH));
            if (r.Right <= Area.Width + 2 && r.Bottom <= Area.Height + 2 && p.X >= 0 && p.Y >= 0 && Free(r, Roots.Where(o => o != i && o.X >= 0).Select(RectOf))) { i.X = p.X; i.Y = p.Y; }
            else later.Add((i, p));
        }
        foreach (var (i, p) in later) Place(i, p);
        Cfg.GridW = CellW; Cfg.GridH = CellH;
    }

    public static Item NewGroup(string name, IEnumerable<Item> items, string mode = "Dossier", string symbol = null)
    {
        var g = new Item { Kind = "group", Name = name, Mode = mode, Symbol = symbol, Order = Cfg.Items.Count(i => i.IsGroup), W = CellW * 4 + 20, H = Header + CellH * 2 + 14 };
        Cfg.Items.Add(g);
        foreach (var i in items.ToList()) Join(i, g);
        return g;
    }
    public static void Join(Item i, Item g, int? at = null)
    {
        if (i.IsGroup || i.IsWidget || i == g) return;
        var l = Store.Children(g).Where(c => c != i).ToList();
        i.Parent = g.Id; i.X = i.Y = -1;
        l.Insert(Math.Clamp(at ?? l.Count, 0, l.Count), i);
        for (int k = 0; k < l.Count; k++) l[k].Order = k;
    }
    /// Défait un groupe : son contenu revient sur le bureau.
    public static void Dissolve(Item g)
    {
        var kids = Cfg.Items.Where(i => i.Parent == g.Id).ToList();
        var p = new Point(g.X, g.Y);
        Cfg.Items.Remove(g);
        foreach (var k in kids) { k.Parent = null; k.X = k.Y = -1; }
        foreach (var k in kids.Where(k => !k.Hidden && !k.Missing).OrderBy(k => k.Order)) Place(k, p);
    }

    // ---------- Catégories ----------
    static readonly Dictionary<string, string> targets = new();
    public static string Target(string p)
    {
        if (targets.TryGetValue(p, out var t)) return t;
        t = "";
        try
        {
            var ext = Path.GetExtension(p).ToLowerInvariant();
            if (ext == ".url") t = File.ReadLines(p).FirstOrDefault(l => l.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))?[4..] ?? "";
            else if (ext == ".lnk")
            {
                dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic s = sh.CreateShortcut(p); t = $"{s.TargetPath} {s.Arguments}";
            }
        }
        catch { }
        return targets[p] = t;
    }
    static bool Has(string s, params string[] w) => w.Any(x => s.Contains(x, StringComparison.OrdinalIgnoreCase));
    public static string Category(Item i)
    {
        if (i.IsUrl) return "Internet";
        if (!i.IsDisk) return "";
        if (Directory.Exists(i.Path)) return "Dossiers";
        var ext = Path.GetExtension(i.Path).ToLowerInvariant();
        if (ext is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".webp" or ".mp4" or ".mkv" or ".avi" or ".mov" or ".mp3" or ".wav" or ".flac" or ".ogg" or ".psd" or ".svg") return "Médias";
        if (ext is ".txt" or ".pdf" or ".doc" or ".docx" or ".xls" or ".xlsx" or ".ppt" or ".pptx" or ".odt" or ".csv" or ".md" or ".rtf") return "Documents";
        if (ext is not (".lnk" or ".url" or ".exe" or ".bat" or ".cmd")) return "Fichiers";
        string n = Path.GetFileNameWithoutExtension(i.Path), t = Target(i.Path);
        if (Has(t, "steam:", "steamapps", "com.epicgames", "uplay:", "goggalaxy", "battlenet:", "roblox", "riot", "Epic Games", "XboxGames", "Ubisoft", "EA Games", "\\Games\\", "\\Jeux\\", "GOG", "minecraft")
            || Has(n, "steam", "epic games", "battle.net", "ubisoft", "ea app", "gog", "minecraft", "roblox", "riot", "curseforge", "modrinth", "launcher") || n.Equals("EA", StringComparison.OrdinalIgnoreCase)) return "Jeux";
        if (Has(n, "discord", "whatsapp", "teams", "telegram", "zoom", "slack", "messenger", "skype", "signal", "outlook", "thunderbird")) return "Communication";
        if (Has(n, "chrome", "firefox", "edge", "opera", "brave", "vivaldi") || t.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return "Internet";
        if (Has(n, "unity", "blender", "visual studio", "code", "git", "android studio", "godot", "unreal", "photoshop", "gimp", "krita", "figma", "premiere", "resolve", "obs", "audacity", "notepad++", "cursor", "claude", "arduino", "python")) return "Création";
        return "Applications";
    }
    static string SymbolOf(string cat) => cat switch
    {
        "Jeux" => "\uE7FC", "Internet" => "\uE774", "Communication" => "\uE8BD", "Création" => "\uE790", "Dossiers" => "\uE8B7",
        "Médias" => "\uE8B9", "Documents" => "\uE8A5", "Fichiers" => "\uE7B8", _ => "\uE71D"
    };
    public static readonly Dictionary<string, string> Palette = new()
    {
        ["Jeux"] = "#7C5CFF", ["Internet"] = "#2D9CDB", ["Communication"] = "#27AE60", ["Création"] = "#F2784B", ["Dossiers"] = "#F2B134",
        ["Médias"] = "#E84A8A", ["Documents"] = "#4A7DE8", ["Fichiers"] = "#7A8699", ["Applications"] = "#1FB5A8"
    };

    /// Range tout ce qui traîne sur le bureau dans des groupes par catégorie.
    public static int AutoGroup(string mode, bool symbols, bool colors)
    {
        int n = 0;
        var loose = Roots.Where(i => i.Kind == "file").GroupBy(Category).Where(g => g.Key != "").ToList();
        foreach (var g in loose)
        {
            var old = Cfg.Items.FirstOrDefault(i => i.IsGroup && i.Name == g.Key);
            if (old == null && g.Count() < 2) continue;
            var items = g.OrderBy(i => i.Label).ToList();
            if (old != null) foreach (var i in items) Join(i, old);
            else
            {
                var ng = NewGroup(g.Key, items, mode, symbols ? SymbolOf(g.Key) : null);
                if (colors) ng.Color = Palette[g.Key];
                int cols = Math.Clamp((int)Math.Ceiling(Math.Sqrt(items.Count * 1.6)), 2, 5), rows = Math.Clamp((int)Math.Ceiling(items.Count / (double)cols), 1, 3);
                ng.W = cols * CellW + 22; ng.H = Header + rows * CellH + 12;
            }
            n += items.Count;
        }
        Arrange();
        return n;
    }
}
