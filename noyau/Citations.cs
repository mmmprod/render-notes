using System.Buffers;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Annoter;

/// Les images et vidéos qu'un texte cite : page, script, projet Blender ou Premiere, aussi gros soit-il.
static partial class Citations
{
    /// Le nom cité, et son dossier quand le texte le dit ; tout en minuscules.
    public readonly record struct Citee(string Nom, string Parent);

    const int Tampon = 4 << 20, Recul = 500; // recul : longueur de chemin lue avant l'extension
    static readonly HashSet<string> textes = new([".html", ".htm", ".json", ".md", ".txt", ".csv", ".py", ".xml", ".fcpxml", ".prproj", ".blend"], StringComparer.OrdinalIgnoreCase);
    static readonly byte[][] extensions = [.. new[] { "png", "jpg", "jpeg", "webp", "mp4", "mov", "m4v", "webm", "mkv" }.Select(Encoding.ASCII.GetBytes)];
    static readonly char[] douces = [.. " '(),;=[]{}:"]; // ce qui peut précéder un nom dans une phrase

    public static bool EstTexte(string fichier) => textes.Contains(Path.GetExtension(fichier));

    /// Copilote, projet Blender ou montage : une image qui y figure sert vraiment.
    public static bool EstTravail(string fichier) => Path.GetFileName(fichier).StartsWith("COPILOTE", StringComparison.OrdinalIgnoreCase)
        || Path.GetExtension(fichier).ToLowerInvariant() is ".blend" or ".prproj" or ".fcpxml";

    public static bool FinitPar(string s, string nom) => s.EndsWith(nom, StringComparison.Ordinal) && (s.Length == nom.Length || douces.Contains(s[^(nom.Length + 1)]));

    /// Lève une exception si le texte ne se lit pas jusqu'au bout.
    public static HashSet<Citee> Lire(Stream fichier)
    {
        var tete = new byte[4];
        int n = fichier.ReadAtLeast(tete, 4, false);
        fichier.Position = 0;
        using Stream s = n == 4 && tete.AsSpan().SequenceEqual<byte>([0x28, 0xb5, 0x2f, 0xfd]) ? new ZstdSharp.DecompressionStream(fichier) // Blender compressé
            : n >= 2 && tete[0] == 0x1f && tete[1] == 0x8b ? new GZipStream(fichier, CompressionMode.Decompress) : fichier; // Premiere, anciens Blender
        var vus = new HashSet<Citee>();
        var b = ArrayPool<byte>.Shared.Rent(Tampon);
        try
        {
            for (int garde = 0, de = 0; ;)
            {
                int fin = garde + s.ReadAtLeast(b.AsSpan(garde, Tampon - garde), Tampon - garde, false);
                bool dernier = fin < Tampon;
                int limite = dernier ? fin : fin - 8;
                for (int i = de; i < limite;)
                {
                    int j = b.AsSpan(i, limite - i).IndexOf((byte)'.');
                    if (j < 0) break;
                    i += j + 1;
                    foreach (var e in extensions)
                        if (fin - i >= e.Length && Ascii.EqualsIgnoreCase(b.AsSpan(i, e.Length), e))
                        {
                            int a = i - 1;
                            while (a > 0 && i - a < Recul && !Arret(b[a - 1])) a--;
                            Noter(vus, Encoding.UTF8.GetString(b, a, i + e.Length - a));
                            break;
                        }
                }
                if (dernier) return vus;
                garde = Recul + 16;
                b.AsSpan(limite - Recul - 8, garde).CopyTo(b);
                de = Recul + 8;
            }
        }
        finally { ArrayPool<byte>.Shared.Return(b); }
    }

    static bool Arret(byte c) => c < 32 || "\"<>|*?`"u8.Contains(c);

    [GeneratedRegex(@"\\u([0-9a-fA-F]{4})")]
    private static partial Regex Echappe { get; }

    static void Noter(HashSet<Citee> vus, string s)
    {
        if (s.Contains('\\')) s = Echappe.Replace(s, m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
        if (s.Contains('%')) s = Uri.UnescapeDataString(s);
        if (s.Contains('&')) s = WebUtility.HtmlDecode(s);
        var p = s.Replace('\\', '/').ToLowerInvariant().Split('/');
        var nom = p[^1].Trim();
        var parent = p[..^1].LastOrDefault(x => x.Trim() != "", "").Trim(); // les barres doublées du JSON laissent des vides
        vus.Add(new(nom, parent is "." or ".." ? "" : parent));
        // « voir l'image a.png » : le nom commence peut-être après un espace ou une ponctuation.
        while (nom.IndexOfAny(douces) is >= 0 and var i) vus.Add(new(nom = nom[(i + 1)..].Trim(), ""));
    }
}
