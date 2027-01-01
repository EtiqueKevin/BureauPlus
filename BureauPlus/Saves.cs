namespace BureauPlus;

/// Bureaux sauvegardés : forme, groupes, thème et positions, avec une miniature.
public static class Saves
{
    public const string Auto = "Bureau précédent (auto)";
    static string F(string n, string ext) => Path.Combine(Store.ProfilesDir, n + ext);
    public static string Image(string n) => F(n, ".png");
    public static bool Exists(string n) => File.Exists(F(n, ".json"));
    public static List<string> All() => Directory.Exists(Store.ProfilesDir)
        ? Directory.GetFiles(Store.ProfilesDir, "*.json").OrderBy(f => Path.GetFileNameWithoutExtension(f) == Auto ? 1 : 0).ThenBy(File.GetCreationTimeUtc).Select(Path.GetFileNameWithoutExtension).ToList() : new();
    public static string Clean(string n) { foreach (var c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_'); return n.Trim().TrimEnd('.'); }

    public static void Save(string n)
    {
        Directory.CreateDirectory(Store.ProfilesDir); var tmp = F(n, ".tmp"); File.WriteAllText(tmp, Store.Dump()); File.Move(tmp, F(n, ".json"), true);
        try { Desk.Main.Thumbnail(Image(n)); } catch { }   // la miniature est un bonus
    }
    /// Demande un nom puis enregistre ; renvoie faux si annulé.
    public static bool Ask(string proposal = "Mon bureau")
    {
        var n = Dialogs.Ask("Nom de la sauvegarde", proposal); if (string.IsNullOrWhiteSpace(n)) return false; n = Clean(n); if (n == "") return false;
        if (Exists(n) && MessageBox.Show($"« {n} » existe déjà. Le remplacer par le bureau actuel ?", "BureauPlus", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return false;
        Save(n); return true;
    }
    public static void Load(string n)
    {
        Config c; try { c = Store.Parse(File.ReadAllText(F(n, ".json"))); } catch (Exception e) { MessageBox.Show(e.Message, "Sauvegarde illisible"); return; }
        Store.PushUndo(); try { Save(Auto); } catch (IOException) { }   // le bureau quitté reste toujours récupérable
        c.Screens = Store.Cfg.Screens; Store.Cfg = c; Desk.Main.Loaded_(); App.SettingsRefresh();
    }
    public static void Rename(string n)
    {
        var to = Dialogs.Ask("Nouveau nom", n); if (string.IsNullOrWhiteSpace(to)) return; to = Clean(to); if (to == "" || to == n) return;
        if (Exists(to)) { MessageBox.Show("Ce nom est déjà pris.", "BureauPlus"); return; }
        File.Move(F(n, ".json"), F(to, ".json")); if (File.Exists(Image(n))) File.Move(Image(n), Image(to), true);
    }
    public static void Delete(string n) { File.Delete(F(n, ".json")); File.Delete(Image(n)); }
}
