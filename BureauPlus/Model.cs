using System.Text.Json;
using System.Text.Json.Serialization;
namespace BureauPlus;

/// Un élément du bureau : fichier, icône système, groupe virtuel ou widget.
public class Item
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Kind { get; set; } = "file";      // file | group | clock | note
    public string Path { get; set; }
    public string Name { get; set; }                // nom affiché (le vrai fichier n'est pas renommé)
    public string IconPath { get; set; }            // image personnalisée
    public string Symbol { get; set; }              // glyphe
    public string Color { get; set; }               // couleur personnalisée
    public string Font { get; set; }
    public double Scale { get; set; } = 1;
    public double X { get; set; } = -1;
    public double Y { get; set; } = -1;
    public double W { get; set; }
    public double H { get; set; }
    public string Parent { get; set; }
    public int Order { get; set; }
    public bool Hidden { get; set; }
    public string Mode { get; set; } = "Dossier";   // Dossier | Zone
    public bool Collapsed { get; set; }
    public bool Docked { get; set; }                // ancien format : groupe rangé dans la barre, converti en section
    public string BgPath { get; set; }              // sections : image de fond choisie
    public string Text { get; set; }
    [JsonIgnore] public bool Missing;
    [JsonIgnore] public bool IsGroup => Kind == "group";
    [JsonIgnore] public bool IsZone => IsGroup && Mode == "Zone";
    [JsonIgnore] public bool IsWidget => Kind is not ("file" or "group");
    [JsonIgnore] public bool IsSystem => Path != null && Path.StartsWith("::");
    [JsonIgnore] public bool IsUrl => Path != null && Path.StartsWith("http", StringComparison.OrdinalIgnoreCase);
    [JsonIgnore] public bool IsDisk => Kind == "file" && !IsSystem && !IsUrl;
    [JsonIgnore] public string Label
    {
        get
        {
            if (!string.IsNullOrEmpty(Name)) return Name;
            if (IsGroup) return "Groupe";
            if (Path == null) return "";
            if (Directory.Exists(Path)) return System.IO.Path.GetFileName(Path);
            var ext = System.IO.Path.GetExtension(Path).ToLowerInvariant();
            return ext is ".lnk" or ".url" ? System.IO.Path.GetFileNameWithoutExtension(Path) : System.IO.Path.GetFileName(Path);
        }
    }
}

/// Tout ce qui est purement visuel : exportable et importable comme un thème.
public class Theme
{
    // Fond
    public string WpMode { get; set; } = "Fond Windows";
    public string WpPath { get; set; } = "";
    public string WpFolder { get; set; } = "";
    public double WpMinutes { get; set; } = 10;
    public string WpFit { get; set; } = "Remplir";
    public string Bg1 { get; set; } = "#1B2A4A";
    public string Bg2 { get; set; } = "#5B3E8C";
    public double BgAngle { get; set; } = 45;
    public double Blur { get; set; }
    public double Dim { get; set; }
    public string TintColor { get; set; } = "#5B7CFA";
    public double Tint { get; set; }
    // Icônes
    public double Size { get; set; } = 60;
    public double GapX { get; set; } = 40;
    public double GapY { get; set; } = 14;
    public string Plate { get; set; } = "Verre";
    public string Shape { get; set; } = "Squircle";
    public string Plate1 { get; set; } = "#FFFFFF";
    public string Plate2 { get; set; } = "#8FA8FF";
    public double PlateOpacity { get; set; } = 0.18;
    public double IconRatio { get; set; } = 0.64;
    public string Filter { get; set; } = "Aucun";
    public string FilterColor { get; set; } = "#7FA6FF";
    public double Outline { get; set; } = 1;
    public string OutlineColor { get; set; } = "#66FFFFFF";
    public double Shadow { get; set; } = 0.35;
    public double Glow { get; set; }
    public string GlowColor { get; set; } = "#5B7CFA";
    public string Hover { get; set; } = "Zoom";
    // Texte
    public string LabelMode { get; set; } = "Toujours";
    public string Font { get; set; } = "Segoe UI Variable Text";
    public double FontSize { get; set; } = 12;
    public string LabelColor { get; set; } = "#FFFFFF";
    public bool Bold { get; set; }
    public bool LabelShadow { get; set; } = true;
    // Groupes
    public string GroupColor { get; set; } = "#FFFFFF";
    public double GroupOpacity { get; set; } = 0.16;
    public double GroupRadius { get; set; } = 18;
    public bool GroupGlass { get; set; } = true;
    public string GroupTextColor { get; set; } = "#FFFFFF";
    public string Preview { get; set; } = "3 × 3";
    public string Accent { get; set; } = "#5B7CFA";

    public Theme Clone() => JsonSerializer.Deserialize<Theme>(JsonSerializer.Serialize(this));
    public void KeepWallpaperOf(Theme o)
    {
        WpMode = o.WpMode; WpPath = o.WpPath; WpFolder = o.WpFolder; WpMinutes = o.WpMinutes; WpFit = o.WpFit;
        Bg1 = o.Bg1; Bg2 = o.Bg2; BgAngle = o.BgAngle; Blur = o.Blur; Dim = o.Dim; TintColor = o.TintColor; Tint = o.Tint;
    }
}

public class Config
{
    public Theme Theme { get; set; } = new();
    public List<Item> Items { get; set; } = new();
    public bool Snap { get; set; } = true;
    public bool Locked { get; set; }
    public string Screens { get; set; } = "Écran principal";   // voir Desk.ScreenModes
    public bool SingleClick { get; set; }
    public bool PauseVideo { get; set; } = true;
    public string Direction { get; set; } = "Colonnes à gauche";
    public string Layout { get; set; } = "Libre";    // voir Board.Layouts
    public bool SectionsReady { get; set; }
    public bool LiveArt { get; set; } = true;
    public bool TitleTop { get; set; } = true;            // titre des sections en haut plutôt qu'au-dessus des icônes
    public string IconStyle { get; set; } = "Grille";     // Grille | Liste | Quinconce
    public string IconAnchor { get; set; } = "Bas";       // Haut | Centre | Bas
    public string Ambience { get; set; } = "Aucune";
    public bool DockTop { get; set; }
    public string DockStyle { get; set; } = "Pilule";     // Pilule | Îlots | Pleine largeur
    public double DockSize { get; set; } = 46;
    public bool DockWave { get; set; } = true;
    public List<string> DockModules { get; set; } = new() { "Affichages", "Musique", "Widgets", "Heure" };
    public bool PanelPinned { get; set; }
        public List<string> Pins { get; set; } = new();  // sections : raccourcis choisis pour la barre du bas (copies, dans l'ordre)
    public string MiscId { get; set; }               // section qui reçoit les icônes sans groupe
    public int Version { get; set; }
    public double GridW { get; set; }
    public double GridH { get; set; }
}

public static class Store
{
    public static readonly string Dir = Environment.GetEnvironmentVariable("BUREAUPLUS_DATA")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".bureauplus");
    public static string ProfilesDir => Path.Combine(Dir, "profils");
    static string FilePath => Path.Combine(Dir, "config.json");
    public static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    public static Config Cfg = new();
    public static bool FirstRun;
    static readonly List<string> undo = new();
    static DateTime lastUndo;
    static DispatcherTimer timer;

    public static Theme T => Cfg.Theme;
    public static string Dump() => JsonSerializer.Serialize(Cfg, Json);
    public static Config Parse(string s)
    {
        var c = JsonSerializer.Deserialize<Config>(s) ?? throw new InvalidDataException("Fichier vide");
        c.Theme ??= new(); c.Items ??= new(); c.Pins ??= new(); c.DockModules ??= new();
        return c;
    }

    public static void Load()
    {
        Directory.CreateDirectory(ProfilesDir);
        FirstRun = !File.Exists(FilePath);
        if (FirstRun) return;
        try { Cfg = Parse(File.ReadAllText(FilePath)); }
        catch
        {
            // Config illisible : on la garde de côté et on essaie la sauvegarde précédente.
            try { File.Copy(FilePath, FilePath + ".illisible", true); Cfg = Parse(File.ReadAllText(FilePath + ".bak")); }
            catch { FirstRun = true; }
        }
    }
    public static void SaveNow()
    {
        timer?.Stop();
        try
        {
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, Dump());
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, FilePath + ".bak"); else File.Move(tmp, FilePath);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
    public static void SaveLater()
    {
        if (timer == null) { timer = new() { Interval = TimeSpan.FromMilliseconds(500) }; timer.Tick += (_, _) => SaveNow(); }
        timer.Stop(); timer.Start();
    }
    /// Mémorise l'état pour Ctrl+Z. Les changements continus (curseurs) sont fusionnés.
    public static void PushUndo(bool merge = false)
    {
        if (merge && (DateTime.Now - lastUndo).TotalSeconds < 1.5) { lastUndo = DateTime.Now; return; }
        lastUndo = merge ? DateTime.Now : default;
        undo.Add(Dump());
        if (undo.Count > 40) undo.RemoveAt(0);
    }
    public static bool Undo()
    {
        if (undo.Count == 0) return false;
        Cfg = Parse(undo[^1]); undo.RemoveAt(undo.Count - 1); lastUndo = default;
        return true;
    }
    public static IEnumerable<Item> Children(Item g) =>
        Cfg.Items.Where(i => i.Parent == g.Id && !i.Hidden && !i.Missing).OrderBy(i => i.Order);
    public static Item Find(string id) => Cfg.Items.FirstOrDefault(i => i.Id == id);
}
