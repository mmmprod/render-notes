using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Annoter.Essais;

/// L'écran et les fichiers d'images de Windows, rendus en points bruts à Numero et Comparaison.
static class Images
{
    public static Bitmap Ecran()
    {
        var r = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        var b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(b);
        g.CopyFromScreen(r.Location, Point.Empty, r.Size);
        return b;
    }

    public static void Capturer(string fichier) { using var b = Ecran(); b.Save(fichier, ImageFormat.Png); }
    /// L'écran, en petit, écrit dans le journal : c'est le seul endroit d'où il se relit partout.
    public static void AuJournal()
    {
        using var b = Ecran(); using var p = new Bitmap(b, b.Width * 720 / b.Height, 720); using var m = new MemoryStream();
        p.Save(m, ImageFormat.Jpeg);
        foreach (var x in Convert.ToBase64String(m.ToArray()).Chunk(4000)) Console.WriteLine("ECHEC64 " + new string(x));
    }
    /// Le milieu du bouton violet de la moitié gauche de l'écran, ou null.
    public static (int x, int y)? Bouton()
    {
        using var b = Ecran();
        var p = Points(b, out int pas);
        // un dégradé de violets : seules comptent les lignes d'au moins 60 points violets de suite, pas les reflets autour des lettres
        int x0 = b.Width, y0 = b.Height, x1 = -1, y1 = -1;
        for (int y = 0; y < b.Height; y++)
            for (int x = 0, suite = 0; x < b.Width / 2; x++)
            {
                int o = y * pas + x * 3;
                suite = p[o] > 145 && p[o + 1] < 110 && p[o + 2] is > 90 and < 200 && p[o] - p[o + 1] > 100 ? suite + 1 : 0;
                if (suite >= 60) { x0 = Math.Min(x0, x - suite + 1); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            }
        return y1 - y0 is > 15 and < 90 ? ((x0 + x1) / 2, (y0 + y1) / 2) : null;
    }

    /// Le premier coin magenta d'une vignette d'essai, ou null.
    public static (int x, int y)? Repere()
    {
        using var b = Ecran();
        var p = Points(b, out int pas);
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) if (Numero.Repere(p, y * pas + x * 3)) return (x, y);
        return null;
    }

    public static int? NumeroALEcran() { using var b = Ecran(); return Lu(b); }
    public static int? NumeroDe(string fichier) { using var b = new Bitmap(fichier); return Lu(b); }
    static int? Lu(Bitmap b) => Numero.Lire(Points(b, out int pas), b.Width, b.Height, pas);

    public static (int x, int y, double k)? Page(double largeur, double hauteur)
    {
        using var b = Ecran();
        return Numero.Page(Points(b, out int pas), b.Width, b.Height, pas, largeur, hauteur);
    }

    public static (bool invisible, string dit) Ecart(string a, string b)
    {
        using Bitmap x = new(a), y = new(b);
        return x.Size == y.Size ? Comparaison.Ecart(Points(x, out _), Points(y, out _)) : (false, "tailles différentes, " + x.Size + " et " + y.Size);
    }

    /// Le même écran, à part les « bas » dernières lignes et l'arrondi de quelques points, invisible, qui change d'un dessin à l'autre.
    public static (bool oui, string dit) Pareil(string a, string b, int bas)
    {
        using Bitmap x = new(a), y = new(b);
        if (x.Size != y.Size) return (false, "tailles différentes");
        byte[] p = Points(x, out int pas), q = Points(y, out _);
        int n = 0, max = 0, g = int.MaxValue, d1 = 0, h = int.MaxValue, b1 = 0;
        for (int i = 0; i < pas * (x.Height - bas); i++) { int d = Math.Abs(p[i] - q[i]); max = Math.Max(max, d); if (d <= 3) continue; n++; int cx = i % pas / 3, cy = i / pas; g = Math.Min(g, cx); d1 = Math.Max(d1, cx); h = Math.Min(h, cy); b1 = Math.Max(b1, cy); }
        return (max <= 12 && n < 200, n + " valeurs diffèrent de plus de 3 sur 255, " + max + " au plus" + (n == 0 ? "" : $", entre {g},{h} et {d1},{b1}"));
    }

    /// Trois octets par point ; pas : octets par ligne.
    static byte[] Points(Bitmap b, out int pas)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        try
        {
            pas = d.Stride;
            var p = new byte[pas * b.Height];
            Marshal.Copy(d.Scan0, p, 0, p.Length);
            return p;
        }
        finally { b.UnlockBits(d); }
    }
}
