using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Annoter;

/// Les fonctions de fichiers que Windows réserve aux apps enfermées : elles n'ouvrent que ce que la personne a donné.
public sealed unsafe partial class DisqueWindows : IDisque
{
    const int AccesRefuse = 5, Introuvable = 2, CheminIntrouvable = 3, ExisteDeja = 183, PartageRefuse = 32, VerrouPose = 33, RemplacementRefuse = 1175, DisqueFixe = 3;

    public List<Entree> Lister(string dossier)
    {
        var l = new List<Entree>();
        FindData d;
        var h = FindFirstFileExFromAppW(Path.Combine(dossier, "*"), 1, &d, 0, 0, 2);
        if (h == -1) return l;
        do
        {
            var nom = new string(d.Nom);
            if (nom is not ("." or "..")) l.Add(Lue(nom, d.Attributs, d.Dates[4], d.Dates[5], d.TailleHaut, d.TailleBas));
        } while (FindNextFileW(h, &d));
        FindClose(h);
        l.Sort((a, b) => string.CompareOrdinal(a.Nom, b.Nom));
        return l;
    }

    public Entree? Voir(string chemin)
    {
        Attributs a;
        return GetFileAttributesExFromAppW(chemin, 0, &a) ? Lue(Path.GetFileName(chemin), a.Valeur, a.Dates[4], a.Dates[5], a.TailleHaut, a.TailleBas) : null;
    }

    static Entree Lue(string nom, uint attributs, uint bas, uint haut, uint tailleHaut, uint tailleBas) =>
        new(nom, (attributs & 0x10) != 0, (long)tailleHaut << 32 | tailleBas, DateTime.FromFileTimeUtc((long)haut << 32 | bas));

    public Stream Ouvrir(string fichier) => Fichier(fichier, 0x80000000, 7, 3, FileAccess.Read);

    public Stream Creer(string fichier) => Fichier(fichier, 0x40000000, 0, 1, FileAccess.Write);

    static FileStream Fichier(string nom, uint acces, uint partage, uint creation, FileAccess mode)
    {
        var h = CreateFileFromAppW(nom, acces, partage, 0, creation, 0x80, 0);
        if (h.IsInvalid) throw Erreur(nom);
        return new FileStream(h, mode);
    }

    public void Ecrire(string fichier, byte[] contenu)
    {
        var tmp = fichier + ".tmp";
        using (var s = Fichier(tmp, 0x40000000, 0, 2, FileAccess.Write)) s.Write(contenu);
        Insister(() => Voir(fichier) == null ? MoveFileFromAppW(tmp, fichier) : ReplaceFileFromAppW(fichier, tmp, null, 2, 0, 0), fichier);
    }

    /// Un antivirus ou l'indexation lit un fichier tout neuf, et Windows refuse alors d'y toucher : on attend qu'il le lâche.
    /// Une vraie interdiction, elle, est dite aussitôt ou presque.
    static void Insister(Func<bool> geste, string nom)
    {
        for (long debut = Environment.TickCount64; !geste(); Thread.Sleep(40))
        {
            int patience = Marshal.GetLastPInvokeError() switch
            {
                PartageRefuse or VerrouPose => 5000,
                AccesRefuse or RemplacementRefuse or RemplacementRefuse + 1 or RemplacementRefuse + 2 => 200,
                _ => 0
            };
            if (Environment.TickCount64 - debut >= patience) throw Erreur(nom);
        }
    }

    public void CreerDossier(string dossier)
    {
        if (Voir(dossier) != null) return;
        if (Path.GetDirectoryName(dossier) is { Length: > 3 } parent) CreerDossier(parent);
        if (!CreateDirectoryFromAppW(dossier, 0) && Marshal.GetLastPInvokeError() != ExisteDeja) throw Erreur(dossier);
    }

    public void Deplacer(string de, string vers) => Insister(() => MoveFileFromAppW(de, vers), de);
    public void Effacer(string fichier) => Insister(() => DeleteFileFromAppW(fichier), fichier);
    public void EffacerDossier(string dossier) { if (!RemoveDirectoryFromAppW(dossier)) throw Erreur(dossier); }

    public long PlaceCorbeille(string fichier)
    {
        var racine = Path.GetPathRoot(fichier) ?? "";
        if (GetDriveTypeW(racine) != DisqueFixe) return 0; // clé USB, réseau : Windows n'y a pas de Corbeille
        const string explorateur = @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume", regles = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        using (var r = Registry.CurrentUser.OpenSubKey(regles)) if (r?.GetValue("NoRecycleFiles") is int and not 0) return 0;
        using var k = Registry.CurrentUser.OpenSubKey(explorateur);
        if (k == null) return long.MaxValue; // jamais réglée : la taille d'origine de Windows
        // Windows ne dit pas à l'app sur quel volume est le fichier (vu à l'essai) : le réglage le plus serré vaut pour tous
        return k.GetSubKeyNames().Select(v =>
        {
            using var w = k.OpenSubKey(v);
            return w?.GetValue("NukeOnDelete") is int and not 0 ? 0 : w?.GetValue("MaxCapacity") is int mo ? (long)mo << 20 : long.MaxValue;
        }).DefaultIfEmpty(long.MaxValue).Min();
    }

    public void Jeter(string fichier)
    {
        try { Dossiers.Jeter(fichier).GetAwaiter().GetResult(); }
        catch (Exception e) when (e is not IOException) { throw new IOException(e.Message, e); }
    }

    static IOException Erreur(string nom)
    {
        int c = Marshal.GetLastPInvokeError();
        return c is Introuvable or CheminIntrouvable ? new FileNotFoundException(Langue.Tr("introuvable : ", "not found: ") + nom, nom)
            : new IOException((c == AccesRefuse ? Langue.Tr("Windows refuse l'accès à ", "Windows refuses access to ") : Langue.Tr("erreur Windows " + c + " sur ", "Windows error " + c + " on ")) + nom + " : " + new Win32Exception(c).Message, c);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct FindData
    {
        public uint Attributs;
        public fixed uint Dates[6]; // création, accès, écriture
        public uint TailleHaut, TailleBas, R0, R1;
        public fixed char Nom[260];
        public fixed char Court[14];
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Attributs
    {
        public uint Valeur;
        public fixed uint Dates[6];
        public uint TailleHaut, TailleBas;
    }

    const string Api = "api-ms-win-core-file-fromapp-l1-1-0.dll";
    [LibraryImport(Api, SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindFirstFileExFromAppW(string nom, int niveau, FindData* d, int recherche, nint filtre, uint plus);
    [LibraryImport(Api, SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileAttributesExFromAppW(string nom, int niveau, Attributs* a);
    [LibraryImport(Api, SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileFromAppW(string nom, uint acces, uint partage, nint securite, uint creation, uint attributs, nint modele);
    [LibraryImport(Api, SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool MoveFileFromAppW(string de, string vers);
    [LibraryImport(Api, SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReplaceFileFromAppW(string remplace, string par, string? garde, uint options, nint a, nint b);
    [LibraryImport(Api, SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateDirectoryFromAppW(string nom, nint securite);
    [LibraryImport(Api, SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteFileFromAppW(string nom);
    [LibraryImport(Api, SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RemoveDirectoryFromAppW(string nom);
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FindNextFileW(nint h, FindData* d);
    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetDriveTypeW(string racine);
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FindClose(nint h);
}
