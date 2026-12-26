using Annoter;

/// Le disque des essais d'ici. Comme l'app enfermée, il ne montre que les dossiers donnés ; l'app, elle, passe par DisqueWindows.
/// `panne` : un nom de fichier dont la copie échoue, comme sur un disque plein.
sealed class DisqueOrdinaire(string corbeille, string[] donnes, string? panne, long place) : IDisque
{
    bool Donne(string c) => donnes.Any(d => c == d || c.StartsWith(d + "/", StringComparison.Ordinal));
    string Permis(string c) => Donne(c) ? c : throw new IOException("Windows refuse l'accès à " + c);

    public List<Entree> Lister(string d) => !Donne(d) || !Directory.Exists(d) ? [] : [.. new DirectoryInfo(d).EnumerateFileSystemInfos().Select(Lue).OrderBy(e => e.Nom, StringComparer.Ordinal)];
    static Entree Lue(FileSystemInfo i) => new(i.Name, i is DirectoryInfo, i is FileInfo f ? f.Length : 0, i.LastWriteTimeUtc);
    public Entree? Voir(string c) => !Donne(c) ? null : Directory.Exists(c) ? Lue(new DirectoryInfo(c)) : File.Exists(c) ? Lue(new FileInfo(c)) : null;

    public Stream Ouvrir(string f)
    {
        try { return new FileStream(Permis(f), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }
        catch (DirectoryNotFoundException) { throw new FileNotFoundException("introuvable : " + f, f); }
    }

    public void Ecrire(string f, byte[] b) { Directory.CreateDirectory(Path.GetDirectoryName(Permis(f))!); File.WriteAllBytes(f + ".tmp", b); File.Move(f + ".tmp", f, true); }
    public Stream Creer(string f)
    {
        if (!string.IsNullOrEmpty(panne) && f.Contains(panne)) { File.WriteAllText(Permis(f), "à moitié"); throw new IOException("disque plein"); }
        return new FileStream(Permis(f), FileMode.CreateNew, FileAccess.Write);
    }

    public void CreerDossier(string d) => Directory.CreateDirectory(Permis(d));
    public void Effacer(string f) => File.Delete(Permis(f));
    public void EffacerDossier(string d) => Directory.Delete(Permis(d));

    public void Deplacer(string de, string vers)
    {
        if (Permis(de).StartsWith("/dev/shm/") != Permis(vers).StartsWith("/dev/shm/")) throw new IOException("autre disque"); // .NET copierait de lui-même
        if (Directory.Exists(de)) Directory.Move(de, vers); else File.Move(de, vers);
    }

    public long PlaceCorbeille(string f) => place;

    public void Jeter(string f)
    {
        if (corbeille == "") throw new IOException("pas de Corbeille ici");
        Directory.CreateDirectory(corbeille);
        File.Move(Permis(f), Path.Combine(corbeille, Path.GetFileName(f)), true);
    }
}
