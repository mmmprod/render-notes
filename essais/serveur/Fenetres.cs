using Annoter;

/// Les réponses de la personne aux fenêtres de Windows, données d'avance.
sealed class Fenetres(string? dossiers, string? fichier) : IFenetres
{
    readonly Queue<string> choix = new((dossiers ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries));
    public string? Dossier() => choix.TryDequeue(out var d) ? d : null;
    public Choisi? Fichier() => string.IsNullOrEmpty(fichier) ? null : new(fichier, new FileInfo(fichier).Length, () => File.OpenRead(fichier));
    public Choisi? Depose() => Fichier();
    public void Garder(IReadOnlyList<string> dossiers) { }
    public void Montrer(string dossier, IReadOnlyList<string> fichiers) => Console.WriteLine(string.Join(" | ", ["MONTRER " + dossier, .. fichiers.Select(Path.GetFileName)]));
    public void MontrerCorbeille() { }
}
