using System.Buffers.Binary;

namespace Annoter;

/// Lu dans l'index du fichier MP4 ou MOV : l'instant exact de chaque image, et où sont ses octets.
sealed class Mp4
{
    public string Codec = "";
    public double[] Instants = [];
    public double Fin;
    /// Les images dans l'ordre du fichier : place, taille, rang à l'écran ; et celles qui se lisent sans les autres.
    public List<(long Ou, int Taille, int Rang)> Morceaux = [];
    public List<int> Entieres = [];
    /// Le réglage du décodeur H.264 ; vide pour les autres formats.
    public byte[] Reglage = [];

    static uint E32(ReadOnlySpan<byte> b) => BinaryPrimitives.ReadUInt32BigEndian(b);
    static long E64(ReadOnlySpan<byte> b) => BinaryPrimitives.ReadInt64BigEndian(b);

    static IEnumerable<(string Nom, ReadOnlyMemory<byte> Corps)> Boites(ReadOnlyMemory<byte> b)
    {
        while (b.Length >= 8)
        {
            long taille = E32(b.Span), tete = 8;
            if (taille == 1 && b.Length >= 16) (taille, tete) = (E64(b.Span[8..]), 16);
            else if (taille == 0) taille = b.Length;
            if (taille < tete || taille > b.Length) yield break;
            yield return (System.Text.Encoding.Latin1.GetString(b.Span[4..8]), b[(int)tete..(int)taille]);
            b = b[(int)taille..];
        }
    }

    static ReadOnlyMemory<byte>? Dans(ReadOnlyMemory<byte>? b, params string[] chemin)
    {
        foreach (var nom in chemin)
        {
            if (b == null) return null;
            b = Boites(b.Value).Where(x => x.Nom == nom).Select(x => (ReadOnlyMemory<byte>?)x.Corps).FirstOrDefault();
        }
        return b;
    }

    static byte[]? Index(Stream s)
    {
        var tete = new byte[16];
        for (long ou = 0; ou + 8 <= s.Length;)
        {
            s.Position = ou;
            int n = s.ReadAtLeast(tete, 16, false);
            long taille = E32(tete), h = 8;
            if (taille == 1 && n == 16) (taille, h) = (E64(tete.AsSpan(8)), 16);
            else if (taille == 0) taille = s.Length - ou;
            if (taille < h || ou + taille > s.Length) return null; // fichier incomplet
            if (tete.AsSpan(4, 4).SequenceEqual("moov"u8))
            {
                if (taille > 256 << 20) return null;
                var b = new byte[taille - h];
                s.Position = ou + h;
                s.ReadExactly(b);
                return b;
            }
            ou += taille;
        }
        return null;
    }

    /// Rien si l'index ne se lit pas : la page mesure alors la cadence elle-même.
    public static Mp4? Lire(Stream s)
    {
        try { return Index(s) is { } moov ? Lire(moov) : null; }
        catch (Exception e) when (e is IOException or ArgumentException or IndexOutOfRangeException or OverflowException or NullReferenceException or InvalidOperationException) { return null; }
    }

    static ReadOnlyMemory<byte>? Piste(ReadOnlyMemory<byte> moov)
    {
        foreach (var (nom, corps) in Boites(moov))
            if (nom == "trak" && Dans(corps, "mdia", "hdlr") is { Length: >= 12 } h && h.Span[8..12].SequenceEqual("vide"u8)) return corps;
        return null;
    }

    /// Largeur, hauteur et durée en secondes, sans dérouler les images ; rien si elles ne se lisent pas.
    public static (int L, int H, double Duree)? Dimensions(Stream s)
    {
        try
        {
            if (Index(s) is not { } moov || Piste(moov) is not { } piste || Dans(piste, "mdia", "minf", "stbl", "stsd") is not { Length: >= 44 } stsd || Dans(piste, "mdia", "mdhd") is not { Length: >= 20 } mdhd) return null;
            var t = mdhd.Span;
            double duree = t[0] == 1 ? (double)E64(t[24..]) / E32(t[20..]) : (double)E32(t[16..]) / E32(t[12..]);
            int l = BinaryPrimitives.ReadUInt16BigEndian(stsd.Span[40..]), h = BinaryPrimitives.ReadUInt16BigEndian(stsd.Span[42..]);
            return l > 0 && h > 0 ? (l, h, duree) : null;
        }
        catch (Exception e) when (e is IOException or ArgumentException or IndexOutOfRangeException or OverflowException) { return null; }
    }

    static Mp4? Lire(ReadOnlyMemory<byte> moov)
    {
        static double Echelle(ReadOnlySpan<byte> h) => E32(h[(h[0] == 1 ? 20 : 12)..]);
        double film = Dans(moov, "mvhd") is { } mvhd ? Echelle(mvhd.Span) : 1000;
        if (Piste(moov) is not { } piste) return null;
        double echelle = Echelle(Dans(piste, "mdia", "mdhd")!.Value.Span);
        var table = Dans(piste, "mdia", "minf", "stbl");
        var info = new Mp4();
        if (Dans(table, "stsd") is { Length: >= 16 } stsd) info.Codec = System.Text.Encoding.Latin1.GetString(stsd.Span[12..16]);
        if (Dans(table, "stts") is not { } stts || echelle == 0) return info;

        var tics = new List<long>();
        long t = 0, pas = 0;
        for (int i = 0, n = checked((int)E32(stts.Span[4..])); i < n; i++)
        {
            uint combien = E32(stts.Span[(8 + 8 * i)..]);
            pas = E32(stts.Span[(12 + 8 * i)..]);
            if (tics.Count + (long)combien > 4_000_000) return info;
            for (; combien > 0; combien--) { tics.Add(t); t += pas; }
        }
        if (tics.Count == 0) return info;
        if (Dans(table, "ctts") is { } ctts)
            for (int i = 0, k = 0, n = checked((int)E32(ctts.Span[4..])); i < n; i++)
            {
                int ecart = (int)E32(ctts.Span[(12 + 8 * i)..]);
                for (uint combien = E32(ctts.Span[(8 + 8 * i)..]); combien > 0 && k < tics.Count; combien--) tics[k++] += ecart;
            }

        double decalage = 0; // liste de montage : décalage de départ de la piste
        if (Dans(piste, "edts", "elst") is { } elst)
        {
            bool longue = elst.Span[0] == 1;
            for (int i = 0, n = checked((int)E32(elst.Span[4..])); i < n; i++)
            {
                var e = elst.Span[(8 + (longue ? 20 : 12) * i)..];
                double duree = longue ? (ulong)E64(e) : E32(e);
                long media = longue ? E64(e[8..]) : (int)E32(e[4..]);
                if (media >= 0) { decalage -= media / echelle; break; }
                decalage += duree / film;
            }
        }
        Decouper(info, table, tics);
        tics.Sort();
        info.Instants = [.. tics.Select(v => v / echelle + decalage)];
        if (pas == 0) pas = (long)(echelle / 24);
        info.Fin = info.Instants[^1] + pas / echelle;
        return info;
    }

    /// Sert à décoder toutes les images d'avance ; si quoi que ce soit manque, la liste reste vide et l'écran s'en passe.
    static void Decouper(Mp4 info, ReadOnlyMemory<byte>? table, List<long> tics)
    {
        if (info.Codec is not ("avc1" or "avc3") || Dans(table, "stsd") is not { Length: > 94 } stsd || Dans(stsd[94..], "avcC") is not { Length: > 6 } reglage
            || Dans(table, "stsz") is not { } stsz || Dans(table, "stsc") is not { } stsc) return;
        var larges = Dans(table, "co64");
        if ((larges ?? Dans(table, "stco")) is not { } places || E32(stsz.Span[8..]) != tics.Count) return;
        var rang = new int[tics.Count];
        int k = 0;
        foreach (var i in Enumerable.Range(0, tics.Count).OrderBy(i => tics[i])) rang[i] = k++;
        uint fixe = E32(stsz.Span[4..]);
        int suites = checked((int)E32(stsc.Span[4..])), paquets = checked((int)E32(places.Span[4..])), s = 0;
        var l = new List<(long, int, int)>(tics.Count);
        for (int p = 0; p < paquets && l.Count < tics.Count; p++)
        {
            while (s + 1 < suites && E32(stsc.Span[(8 + 12 * (s + 1))..]) <= p + 1) s++;
            long ou = larges != null ? E64(places.Span[(8 + 8 * p)..]) : E32(places.Span[(8 + 4 * p)..]);
            for (uint n = E32(stsc.Span[(12 + 12 * s)..]); n > 0 && l.Count < tics.Count; n--)
            {
                int taille = checked((int)(fixe != 0 ? fixe : E32(stsz.Span[(12 + 4 * l.Count)..])));
                l.Add((ou, taille, rang[l.Count]));
                ou += taille;
            }
        }
        if (l.Count < tics.Count) return;
        if (Dans(table, "stss") is { } stss) for (int i = 0, n = checked((int)E32(stss.Span[4..])); i < n; i++) info.Entieres.Add(checked((int)E32(stss.Span[(8 + 4 * i)..])) - 1);
        else info.Entieres.AddRange(Enumerable.Range(0, l.Count));
        (info.Morceaux, info.Reglage) = (l, reglage.ToArray());
    }
}
