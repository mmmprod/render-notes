namespace Annoter.Essais;

/// Lit le numéro porté par une image d'essai, à partir de ses seuls pixels (le dessin est dans essais/videos/fabriquer.py).
/// Au moindre doute, rend null : mieux vaut « illisible » qu'un numéro faux.
/// bgr : trois octets par point ; pas : octets par ligne. L'image peut être plus petite et décalée dans un écran.
static class Numero
{
    public static int? Lire(byte[] bgr, int l, int h, int pas)
    {
        bool Magenta(int x, int y) => Repere(bgr, y * pas + x * 3);
        var (x0, y0, x1, y1, n) = Boite(bgr, l, h, pas);
        double L = x1 - x0 + 1, H = y1 - y0 + 1, c = H / 24;
        // Quatre coins pleins, et rien d'autre de cette couleur : une seule image d'essai, entière.
        if (n == 0 || H < 200 || Math.Abs(n - 4 * c * c) > 1.2 * c * c) return null;
        foreach (var (x, y) in new[] { (c / 2, c / 2), (L - c / 2, c / 2), (c / 2, H - c / 2), (L - c / 2, H - c / 2) })
            if (!Magenta((int)(x0 + x), (int)(y0 + y))) return null;
        int v = 0;
        for (int i = 0; i < 14; i++)
        {
            double u = L * .9 / 14, milieu = x0 + L * .05 + (i + .5) * u - 2, haut = y0 + H * .84;
            int min = 255, max = 0;
            for (int y = (int)(haut + H * .03); y < haut + H * .08; y++)
                for (int x = (int)(milieu - u / 4); x < milieu + u / 4; x++)
                    for (int k = 0; k < 3; k++) { int p = bgr[y * pas + x * 3 + k]; min = Math.Min(min, p); max = Math.Max(max, p); }
            bool noir = max < 30, blanc = min > 246; // plus sévère que le gris de l'app et que le blanc de ses messages, qui pourraient cacher les cases
            if (!noir && !blanc || i == 0 && blanc || i == 1 && noir) return null; // case douteuse, ou témoins faux
            if (i > 1) v = v << 1 | (blanc ? 1 : 0);
        }
        return v == 0 ? null : v;
    }

    /// Où la page de l'app est dessinée à l'écran : elle montre deux carrés magenta de 40 points, dans son premier et son dernier coin.
    /// Rend sa place et le nombre de pixels par point de page, ou null si un coin est caché ou coupé.
    public static (int x, int y, double k)? Page(byte[] bgr, int l, int h, int pas, double largeur, double hauteur)
    {
        var (x0, y0, x1, y1, n) = Boite(bgr, l, h, pas);
        double k = (x1 - x0 + 1) / largeur;
        if (n == 0 || Math.Abs((y1 - y0 + 1) / hauteur / k - 1) > .01) return null;
        for (int y = 1; y < 40 * k - 2; y++)
            for (int x = 1; x < 40 * k - 2; x++)
                if (!Repere(bgr, (y0 + y) * pas + (x0 + x) * 3) || !Repere(bgr, (y1 - y) * pas + (x1 - x) * 3)) return null;
        return (x0, y0, k);
    }

    public static bool Repere(byte[] bgr, int i) => bgr[i] > 200 && bgr[i + 1] < 70 && bgr[i + 2] > 200; // le violet des boutons, 174 86 232, et le bord de ses lettres, 185 48 185, n'en sont pas

    static (int x0, int y0, int x1, int y1, int n) Boite(byte[] bgr, int l, int h, int pas)
    {
        int x0 = l, y0 = h, x1 = -1, y1 = -1, n = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < l; x++)
                if (Repere(bgr, y * pas + x * 3)) { n++; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        return (x0, y0, x1, y1, n);
    }
}
