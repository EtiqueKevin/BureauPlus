namespace BureauPlus;
/// Mesure du démarrage : actif seulement si BUREAUPLUS_TIMING contient un chemin de fichier.
static class Timing
{
    static readonly string file = Environment.GetEnvironmentVariable("BUREAUPLUS_TIMING");
    public static void Mark(string what)
    {
        if (file == null) return;
        File.AppendAllText(file, $"{(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds,6:n0} ms  {what}\n");
    }
}
