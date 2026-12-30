using System.Diagnostics;
using System.Security;
using System.Security.Principal;
namespace BureauPlus;

/// Lancement à l'ouverture de session par le Planificateur de tâches : immédiat,
/// alors que Windows retarde les programmes de la clé Run et du dossier Démarrage.
public static class AutoStart
{
    const string Task = "BureauPlus";
    static (int code, string text) Run(params string[] args)
    {
        var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe")) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi); var err = p.StandardError.ReadToEndAsync(); p.StandardOutput.ReadToEnd(); p.WaitForExit();
        return (p.ExitCode, err.Result.Trim());
    }
    public static bool Enabled => Run("/query", "/tn", Task).code == 0;
    /// Renvoie null si tout va bien, sinon le message d'erreur.
    public static string Set(bool on)
    {
        if (!on) { var d = Run("/delete", "/tn", Task, "/f"); return d.code == 0 ? null : d.text; }
        var user = SecurityElement.Escape(WindowsIdentity.GetCurrent().Name); var exe = SecurityElement.Escape(Environment.ProcessPath);
        // Priorité 4 = normale (7 par défaut, ralentie) ; batterie autorisée ; pas de durée limite.
        var xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{user}</UserId></LogonTrigger></Triggers>
              <Principals><Principal id="A"><UserId>{user}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
              <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>4</Priority></Settings>
              <Actions Context="A"><Exec><Command>{exe}</Command></Exec></Actions>
            </Task>
            """;
        var f = Path.Combine(Store.Dir, "demarrage.xml");
        try { File.WriteAllText(f, xml, System.Text.Encoding.Unicode); var r = Run("/create", "/tn", Task, "/xml", f, "/f"); return r.code == 0 ? null : r.text; }
        finally { File.Delete(f); }
    }
}
