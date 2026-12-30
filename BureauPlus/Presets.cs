namespace BureauPlus;

/// Thèmes prêts à l'emploi du "beautifier".
public static class Presets
{
    public static readonly (string Name, string Desc, Theme T)[] All =
    {
        ("Verre", "Plaques givrées, ton fond Windows", new Theme()),
        ("Néon", "Sombre, lueur violette et cyan", new Theme { WpMode = "Dégradé", Bg1 = "#0B0620", Bg2 = "#2A0B4F", BgAngle = 60, Plate = "Auto sombre", Shape = "Arrondi", PlateOpacity = .95, IconRatio = .62, Outline = 1.5, OutlineColor = "#C04DFF", Glow = .45, GlowColor = "#8A2BFF", Shadow = 0, Hover = "Zoom", LabelColor = "#E9D9FF", GroupColor = "#2A1052", GroupOpacity = .6, GroupTextColor = "#7DF3FF", Accent = "#C04DFF" }),
        ("Pastel", "Doux, pastilles rondes", new Theme { WpMode = "Dégradé", Bg1 = "#FFC9DE", Bg2 = "#B9D4FF", BgAngle = 50, Plate = "Auto pastel", Shape = "Cercle", PlateOpacity = 1, IconRatio = .58, Outline = 0, Shadow = .18, Hover = "Rebond", LabelColor = "#3F3A5A", LabelShadow = false, Bold = true, GroupColor = "#FFFFFF", GroupOpacity = .55, GroupRadius = 28, GroupTextColor = "#3F3A5A", Accent = "#FF7EB3" }),
        ("Épuré", "Icônes nues, texte au survol", new Theme { Dim = .12, Plate = "Aucune", Size = 52, GapX = 34, Outline = 0, Shadow = .4, LabelMode = "Survol", Hover = "Élever", GroupColor = "#000000", GroupOpacity = .28, GroupRadius = 14, Accent = "#FFFFFF" }),
        ("Encre", "Noir et blanc intégral", new Theme { WpMode = "Dégradé", Bg1 = "#2B2D31", Bg2 = "#0F1012", BgAngle = 90, Plate = "Couleur", Plate1 = "#F4F4F2", PlateOpacity = 1, Shape = "Squircle", IconRatio = .6, Filter = "Noir et blanc", Outline = 0, Shadow = .5, Hover = "Élever", LabelColor = "#E8E8E6", GroupColor = "#FFFFFF", GroupOpacity = .12, Accent = "#F4F4F2" }),
        ("Océan", "Toutes les icônes dans un même bleu", new Theme { WpMode = "Dégradé", Bg1 = "#04263B", Bg2 = "#0E7C86", BgAngle = 70, Plate = "Dégradé", Plate1 = "#0B3C5D", Plate2 = "#07283F", PlateOpacity = .9, Shape = "Squircle", IconRatio = .6, Filter = "Teinte", FilterColor = "#4FD8E0", Outline = 1, OutlineColor = "#554FD8E0", Hover = "Zoom", GroupColor = "#06283D", GroupOpacity = .5, Accent = "#4FD8E0" }),
        ("Coucher de soleil", "Chaud, plaques sombres colorées", new Theme { WpMode = "Dégradé", Bg1 = "#FF8A5B", Bg2 = "#6A2C70", BgAngle = 80, Plate = "Auto sombre", PlateOpacity = .85, Shape = "Squircle", IconRatio = .62, Outline = 0, Shadow = .4, Hover = "Rebond", GroupColor = "#3B1240", GroupOpacity = .38, Accent = "#FFC27A" }),
        ("Rétro", "Carrés francs, contour noir", new Theme { WpMode = "Couleur", Bg1 = "#F2C14E", Plate = "Couleur", Plate1 = "#FFF6E0", PlateOpacity = 1, Shape = "Carré", IconRatio = .66, Outline = 2.5, OutlineColor = "#1D1D1D", Shadow = 0, Hover = "Incliner", Font = "Consolas", LabelColor = "#1D1D1D", LabelShadow = false, Bold = true, GroupColor = "#F78154", GroupOpacity = 1, GroupGlass = false, GroupRadius = 0, GroupTextColor = "#1D1D1D", Accent = "#B4436C" }),
        ("Classique", "Comme Windows, sans les flèches", new Theme { Plate = "Aucune", Size = 48, GapX = 34, Outline = 0, Shadow = 0, Hover = "Aucun", GroupColor = "#202020", GroupOpacity = .45, GroupRadius = 8, Accent = "#0078D4" }),
    };

    static Color Hsv(double h, double s, double v)
    {
        double F(double n) { double k = (n + h / 60) % 6; return v - v * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)); }
        return Color.FromRgb((byte)(F(5) * 255), (byte)(F(3) * 255), (byte)(F(1) * 255));
    }
    static T Pick<T>(params T[] a) => a[Random.Shared.Next(a.Length)];

    /// Thème aléatoire mais cohérent : teintes voisines ou opposées, texte toujours lisible.
    public static Theme Surprise(Theme cur)
    {
        double h = Random.Shared.Next(360), h2 = (h + Pick(35, -35, 150, 180)) % 360 + 360; h2 %= 360;
        bool light = Random.Shared.Next(3) == 0;
        var bg = light ? Hsv(h, .25, 1) : Hsv(h, .7, .28); var bg2 = light ? Hsv(h2, .28, .95) : Hsv(h2, .65, .5); var acc = Hsv(h2, .6, .95);
        return new Theme
        {
            Size = cur.Size, GapX = cur.GapX, GapY = cur.GapY, FontSize = cur.FontSize, Font = cur.Font, WpMode = "Dégradé", Bg1 = Look.Hex(bg), Bg2 = Look.Hex(bg2), BgAngle = Random.Shared.Next(20, 120),
            Plate = light ? Pick("Auto pastel", "Couleur") : Pick("Auto sombre", "Verre", "Dégradé"), Plate1 = light ? "#FFFFFF" : Look.Hex(Hsv(h2, .5, .5)), Plate2 = Look.Hex(Hsv(h, .6, .3)), PlateOpacity = light ? .95 : Pick(.35, .7, .9),
            Shape = Pick("Squircle", "Cercle", "Arrondi", "Hexagone"), IconRatio = .58, Filter = Pick("Aucun", "Aucun", "Teinte"), FilterColor = Look.Hex(acc),
            Outline = Pick(0, 1, 1.5), OutlineColor = Look.Hex(Look.A(acc, .5)), Glow = light ? 0 : Pick(0, 0, .3), GlowColor = Look.Hex(acc), Hover = Pick("Zoom", "Rebond", "Élever", "Incliner"),
            LabelColor = light ? "#2E2B45" : "#FFFFFF", LabelShadow = !light, GroupTextColor = light ? "#2E2B45" : "#FFFFFF", GroupColor = light ? "#FFFFFF" : Look.Hex(Hsv(h2, .6, .3)), GroupOpacity = light ? .55 : .45, GroupRadius = Random.Shared.Next(6, 30), Accent = Look.Hex(acc)
        };
    }

    /// Reprend la couleur dominante du fond actuel pour les groupes, la teinte et les contours.
    public static void MatchWallpaper(Theme t)
    {
        if (Look.GlassBmp == null) return;
        var d = Icons.Dominant(Look.GlassBmp); var light = Look.Mix(d, Colors.White, .45);
        t.Accent = t.FilterColor = t.GlowColor = Look.Hex(light); t.GroupColor = Look.Hex(Look.Mix(d, Colors.Black, .45)); t.GroupOpacity = Math.Clamp(t.GroupOpacity, .35, .7);
        t.Plate1 = Look.Hex(Look.Mix(d, Colors.White, .25)); t.Plate2 = Look.Hex(Look.Mix(d, Colors.Black, .4)); t.OutlineColor = Look.Hex(Look.A(light, .5));
        t.LabelColor = t.GroupTextColor = "#FFFFFF"; t.LabelShadow = true;
    }
}
