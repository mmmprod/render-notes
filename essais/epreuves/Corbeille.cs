namespace Annoter.Essais;

/// La Corbeille de Windows, lue comme dans l'Explorateur.
static class Corbeille
{
    /// Le fichier jeté : où Windows le garde, et d'où il vient.
    public static (string garde, dynamic element)? Trouver(string origine)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        dynamic bac = shell.NameSpace(10);
        foreach (dynamic x in bac.Items())
        {
            string dossier = bac.GetDetailsOf(x, 1), nom = x.Name;
            if (string.Equals(dossier, Path.GetDirectoryName(origine), StringComparison.OrdinalIgnoreCase)
                && (nom == Path.GetFileName(origine) || nom == Path.GetFileNameWithoutExtension(origine))) return ((string)x.Path, x);
        }
        return null;
    }

    public static void Montrer() { System.Diagnostics.Process.Start("explorer.exe", "shell:RecycleBinFolder"); Thread.Sleep(4000); }
    public static void Restaurer(dynamic element) => element.InvokeVerb("undelete");
}
