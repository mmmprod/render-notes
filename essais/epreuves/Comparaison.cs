using System.Text;
using System.Text.RegularExpressions;

namespace Annoter.Essais;

/// Compare deux dossiers de notes, fichier par fichier et octet par octet. Seules les dates d'écriture sont neutralisées, et le nom d'un critère, changé depuis la 1.5.
static partial class Comparaison
{
    /// Images : celles qui diffèrent à l'octet, avec ce que dit la comparaison de leurs points.
    public sealed record Bilan(int Identiques, List<string> Images, List<string> Ecarts);

    public static Bilan Comparer(string a, string b, Func<string, string, string?> points)
    {
        List<string> images = [], ecarts = [], A = Fichiers(a), B = Fichiers(b);
        ecarts.AddRange(A.Except(B).Select(f => "manque : " + f));
        ecarts.AddRange(B.Except(A).Select(f => "en trop : " + f));
        int identiques = 0;
        foreach (var f in A.Intersect(B))
        {
            byte[] x = File.ReadAllBytes(Path.Combine(a, f)), y = File.ReadAllBytes(Path.Combine(b, f));
            bool image = f.EndsWith(".jpg");
            if (!image) { x = SansDate(x); y = SansDate(y); }
            if (x.AsSpan().SequenceEqual(y)) identiques++;
            else if (image) images.Add(f + " : " + points(Path.Combine(a, f), Path.Combine(b, f)));
            else ecarts.Add(f + " : " + Premier(x, y));
        }
        return new(identiques, images, ecarts);
    }

    /// Ce qui sépare les points de deux images de même taille, et si l'œil peut le voir : au-delà de 2 niveaux sur 255, oui.
    public static (bool invisible, string dit) Ecart(byte[] x, byte[] y)
    {
        int n = 0, max = 0;
        for (int i = 0; i < x.Length; i++)
        {
            int d = Math.Abs(x[i] - y[i]);
            if (d > 0) { n++; max = Math.Max(max, d); }
        }
        return (max <= 2, n == 0 ? "tous les points sont les mêmes" : (100.0 * n / x.Length).ToString("0.###") + " % des valeurs diffèrent, de " + max + " sur 255 au plus");
    }

    static List<string> Fichiers(string d) => [.. Directory.GetFiles(d, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(d, f)).Order(StringComparer.Ordinal)];
    static byte[] SansDate(byte[] b) => Encoding.Latin1.GetBytes(Dates().Replace(Encoding.Latin1.GetString(b), "DATE").Replace(Latin("Qualité graphique"), Latin("Qualité du rendu")).Replace(Latin("Cohérence et logique"), Latin("Cohérence")).Replace(Latin("- Fidèle à ma demande : n/a\n"), "").Replace(Latin("- Rendu du décor : n/a\n"), "").Replace(Latin("- Fidélité objets et décor : n/a\n"), "").Replace(Latin("- Fidélité du comédien : n/a\n"), ""));
    static string Latin(string s) => Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(s));

    static string Premier(byte[] x, byte[] y)
    {
        int i = x.AsSpan().CommonPrefixLength(y);
        string Autour(byte[] b) => "« " + Encoding.UTF8.GetString(b, Math.Max(0, i - 50), Math.Min(b.Length, i + 50) - Math.Max(0, i - 50)) + " »";
        return "premier écart à l'octet " + i + "\n    1.5 " + Autour(x) + "\n    app " + Autour(y);
    }

    [GeneratedRegex(@"\d{4}-\d\d-\d\d \d\d:\d\d:\d\d")]
    private static partial Regex Dates();
}
