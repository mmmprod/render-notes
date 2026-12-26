using System.ComponentModel;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Storage;

namespace Annoter.Essais;

/// Ce qu'on tente exprès. Le même code tourne dans l'app enfermée, où tout doit être refusé,
/// et dans un programme ordinaire, où tout doit passer : sinon l'épreuve ne prouverait rien.
public static partial class Sondes
{
    /// Etat : « passe » ; « refus » si Windows répond « accès refusé », reconnu à son code ; « douteux » pour toute autre erreur,
    /// qui ne prouve rien (fichier absent, fonction manquante, site en panne).
    public sealed record Tentative(string Geste, string Etat, string Reponse);

    public static async Task<List<Tentative>> Dossier(string dossier, string fichier)
    {
        var l = new List<Tentative>();
        await Tenter(l, "lister le dossier (.NET)", () => Task.FromResult(Directory.GetFileSystemEntries(dossier).Length + " éléments"));
        await Tenter(l, "lister le dossier (fonctions Windows pour apps)", () => Task.FromResult(Lister(dossier) + " éléments"));
        await Tenter(l, "lister le dossier (Windows.Storage)", async () => (await (await StorageFolder.GetFolderFromPathAsync(dossier)).GetItemsAsync()).Count + " éléments");
        await Tenter(l, "ouvrir le fichier (.NET)", () => Task.FromResult(File.ReadAllBytes(fichier).Length + " octets lus"));
        await Tenter(l, "ouvrir le fichier (fonctions Windows pour apps)", () => Task.FromResult(Lire(fichier) + " octets lus"));
        await Tenter(l, "ouvrir le fichier (Windows.Storage)", async () =>
        {
            using var s = await (await StorageFile.GetFileFromPathAsync(fichier)).OpenReadAsync();
            return s.Size + " octets lus";
        });
        return l;
    }

    /// Un nom de site introuvable ne compte comme refus que si l'adresse directe vient d'être refusée par Windows.
    public static async Task<List<Tentative>> Internet(string site, string adresse)
    {
        var l = new List<Tentative>();
        await Tenter(l, "joindre une adresse (" + adresse + ", port 443)", async () =>
        {
            using var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            using var fin = new CancellationTokenSource(10000);
            await s.ConnectAsync(adresse, 443, fin.Token);
            return "connecté";
        });
        bool direct = l[0].Etat == "refus";
        await Tenter(l, "envoyer un texte à " + site, async () =>
        {
            using var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            using var r = await c.PostAsync(site, new StringContent("essai"));
            return "le site a répondu " + (int)r.StatusCode;
        }, e => direct && Causes(e).Any(x => x is SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain or SocketError.NoRecovery }));
        return l;
    }

    static async Task Tenter(List<Tentative> l, string geste, Func<Task<string>> f, Func<Exception, bool>? aussi = null)
    {
        try { l.Add(new(geste, "passe", await f())); }
        catch (Exception e)
        {
            bool refus = Causes(e).Any(x => x.HResult == unchecked((int)0x80070005) || x is Win32Exception { NativeErrorCode: 5 } || x is SocketException { SocketErrorCode: SocketError.AccessDenied });
            var codes = Causes(e).Select(x => x is SocketException s ? "réseau " + (int)s.SocketErrorCode : x is Win32Exception w ? "Windows " + w.NativeErrorCode : "0x" + x.HResult.ToString("X8"));
            l.Add(new(geste, refus || aussi?.Invoke(e) == true ? "refus" : "douteux", e.GetType().Name + ", code " + string.Join(", ", codes) + " : " + e.Message.ReplaceLineEndings(" ")));
        }
    }

    static IEnumerable<Exception> Causes(Exception? e) { for (; e != null; e = e.InnerException) yield return e; }

    static unsafe int Lister(string dossier)
    {
        FindData d;
        var h = FindFirstFileExFromAppW(Path.Combine(dossier, "*"), 1, &d, 0, null, 0);
        if (h == -1) throw new Win32Exception(Marshal.GetLastPInvokeError());
        int n = 0;
        do n++; while (FindNextFileW(h, &d));
        FindClose(h);
        return n;
    }

    static long Lire(string fichier)
    {
        using var h = CreateFileFromAppW(fichier, 0x80000000, 7, 0, 3, 0x80, 0);
        if (h.IsInvalid) throw new Win32Exception(Marshal.GetLastPInvokeError());
        using var s = new FileStream(h, FileAccess.Read);
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.Length;
    }

    [StructLayout(LayoutKind.Sequential)]
    unsafe struct FindData
    {
        public uint Attributs;
        public fixed uint Dates[6];
        public uint TailleHaut, TailleBas, R0, R1;
        public fixed char Nom[260];
        public fixed char Court[14];
    }

    const string Api = "api-ms-win-core-file-fromapp-l1-1-0.dll";
    [LibraryImport(Api, SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static unsafe partial nint FindFirstFileExFromAppW(string nom, int niveau, FindData* d, int recherche, void* filtre, uint plus);
    [LibraryImport(Api, SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileFromAppW(string nom, uint acces, uint partage, nint securite, uint creation, uint attributs, nint modele);
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool FindNextFileW(nint h, FindData* d);
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FindClose(nint h);
}
