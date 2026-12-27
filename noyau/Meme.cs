using System.Diagnostics.CodeAnalysis;
using static Annoter.Langue;

namespace Annoter;

/// La même prise sortie en 480p, 1080p, 4K : la note donnée à l'une vaut pour les autres. Ce sont les images qui le disent, jamais le nom du fichier.
/// Une prise déjà jugée n'est jamais touchée. Presque pareille, retouchée par exemple : l'app demande.
public sealed partial class Noyau
{
    const int Vues = 8, Cases = 32 * 18; // huit images de chaque vidéo, réduites à 32 x 18 en gris, dessinées par l'écran
    bool memes = true; // réglage de la personne
    readonly SortedDictionary<string, bool> apart = new(StringComparer.Ordinal); // elle a tranché : la question ne se pose plus pour ce fichier
    readonly Dictionary<string, (string Chemin, long Taille, string Nom)> douteux = []; // fichier sans note -> celui auquel il ressemble
    readonly Dictionary<string, byte[]> empreintes = [];
    string Empreintes => Path.Combine(Path.GetDirectoryName(reglages)!, "empreintes");

    enum Parente { Aucune, Doute, Meme }

    /// Seuils mesurés sur 224 vrais rendus. Même prise en deux définitions : écart 1,3 à 2,1, pire case 19. Prise retouchée : pire case 38 et plus. Autre sortie du même texte : écart 6,8 et plus.
    static Parente Comparer(byte[] a, byte[] b)
    {
        double somme = 0, pire = 0, semblable = 1;
        int laCase = 0, nettes = 0;
        for (int v = 0; v < Vues; v++)
        {
            ReadOnlySpan<byte> x = a.AsSpan(v * Cases, Cases), y = b.AsSpan(v * Cases, Cases);
            double ecart = 0, sx = 0, sy = 0, xx = 0, yy = 0, xy = 0;
            for (int i = 0; i < Cases; i++)
            {
                int d = Math.Abs(x[i] - y[i]);
                ecart += d; laCase = Math.Max(laCase, d);
                sx += x[i]; sy += y[i]; xx += x[i] * x[i]; yy += y[i] * y[i]; xy += x[i] * y[i];
            }
            ecart /= Cases; somme += ecart; pire = Math.Max(pire, ecart);
            double vx = xx / Cases - sx / Cases * (sx / Cases), vy = yy / Cases - sy / Cases * (sy / Cases);
            if (Math.Min(vx, vy) < 36) continue; // image presque unie : tout s'y ressemble, elle ne prouve rien
            nettes++;
            semblable = Math.Min(semblable, (xy / Cases - sx / Cases * (sy / Cases)) / Math.Sqrt(vx * vy));
        }
        if (nettes < Vues / 2) return Parente.Aucune;
        somme /= Vues;
        return somme < 3 && pire < 4 && laCase <= 28 && semblable >= .985 ? Parente.Meme : somme < 5.5 && semblable >= .9 ? Parente.Doute : Parente.Aucune;
    }

    bool Empreinte(Element e, [NotNullWhen(true)] out byte[]? lue)
    {
        var cle = CleVignette(e);
        lock (verrou) if (empreintes.TryGetValue(cle, out lue)) return true;
        try { lue = Contenu(Path.Combine(Empreintes, cle)); } catch (IOException) { return false; }
        if (lue.Length != Vues * Cases) return false;
        lock (verrou) empreintes[cle] = lue;
        return true;
    }

    /// Ce que l'écran a vu d'une vidéo. Vide : elle ne s'ouvre pas, on ne la redemandera pas.
    Reponse GarderEmpreinte(Demande d)
    {
        if (d.Corps.Length is not (0 or Vues * Cases)) throw new Refus(400, Tr("Image illisible.", "Unreadable image."));
        string fichier;
        lock (verrou) fichier = medias.GetValueOrDefault(Arg(d, "id")) ?? throw new Refus(404, Tr("Fichier inconnu.", "Unknown file."));
        if (disque.Voir(fichier) is not { Dossier: false } vu) throw new Refus(404, Tr("Fichier introuvable.", "File not found."));
        var cle = CleVignette(new(Path.GetFileName(fichier), Path.GetDirectoryName(fichier)!, "", vu.Taille, Secondes(vu.Modifie)));
        var vues = d.Corps.Length == 0 ? new byte[Vues * Cases] : d.Corps; // toute noire, elle ne ressemble à rien
        disque.CreerDossier(Empreintes);
        disque.Ecrire(Path.Combine(Empreintes, cle), vues);
        lock (verrou) empreintes[cle] = vues;
        return Fait(() => { });
    }

    static bool Pareilles((int L, int H, double Duree) a, (int L, int H, double Duree) b) => Math.Abs(a.Duree - b.Duree) < .15 && Math.Abs((double)a.L / a.H / ((double)b.L / b.H) - 1) < .02;

    /// Reprend les notes entre les mêmes prises, et rend les vidéos qu'il reste à regarder pour le savoir.
    Reponse Memes()
    {
        string? n;
        lock (verrou) n = memes ? notes : null;
        List<Element> voir = [];
        int reprises = 0;
        if (n != null)
        {
            var tout = Trouver(out var coupe, out var comptes, false).FindAll(e => e is { Genre: "video", Notes: null });
            Bilan? De(Element e) => comptes.GetValueOrDefault(e.Cle)?.Bilan is { Vide: false } b ? b : null;
            var jugees = tout.Where(e => De(e) is { Suit: false }).OrderByDescending(e => comptes[e.Cle].Change, StringComparer.Ordinal).ToList();
            lock (verrou) douteux.Clear();
            if (jugees.Count > 0)
            {
                var mesurees = jugees.Select(e => (E: e, M: Dimensions(e))).Where(x => x.M != null).ToList();
                foreach (var e in tout)
                {
                    lock (verrou) if (apart.ContainsKey(e.Cle)) continue;
                    if (De(e) is { Suit: false } || Dimensions(e) is not { } m) continue;
                    var proches = mesurees.FindAll(x => x.E.Cle != e.Cle && Pareilles(x.M!.Value, m));
                    if (proches.Count == 0) continue;
                    foreach (var x in proches.Select(x => x.E).Prepend(e)) if (!Empreinte(x, out _) && !voir.Contains(x)) voir.Add(x);
                    if (!Empreinte(e, out var a)) continue;
                    Element? doute = null, meme = null;
                    foreach (var (s, _) in proches)
                        if (!Empreinte(s, out var b)) continue;
                        else if (Comparer(a, b) is var p && p == Parente.Meme) { meme = s; break; }
                        else if (p == Parente.Doute) doute ??= s;
                    if (meme != null) { if (Reprendre(e, meme, true)) reprises++; }
                    else if (doute != null && De(e) == null) lock (verrou) douteux[e.Cle] = (doute.Chemin, doute.Taille, doute.Nom);
                }
            }
            if (!coupe) RangerEmpreintes(tout);
        }
        return Json(j => { j.Cle("look").Liste(voir.Take(40), e => j.Texte(Inscrire(e.Chemin))); j.Cle("same").Entier(reprises); lock (verrou) j.Cle("maybe").Entier(douteux.Count); });
    }

    /// Relit les deux sous le verrou : la personne a pu juger entre-temps.
    bool Reprendre(Element vers, Element de, bool suit)
    {
        lock (verrou)
        {
            if (disque.Voir(vers.Chemin)?.Taille != vers.Taille) return false; // partie depuis
            var (_, source) = DossierDe(de.Chemin, de.Taille);
            var (dossier, r) = DossierDe(vers.Chemin, vers.Taille);
            if (source.Bilan is not { Vide: false, Suit: false } b || r.Bilan is { Vide: false, Suit: false }) return false;
            var neuf = b.Copie(b.De == "" ? de.Nom : b.De);
            neuf.Suit = suit;
            if (r.Bilan is { } a && a.Pareil(neuf)) return false;
            r.Bilan = neuf;
            r.Change = Maintenant;
            Noter(dossier, r);
            return true;
        }
    }

    /// « Même plan que … ? » : oui, la note est reprise ; non, rien. Dans les deux cas, la question ne revient plus.
    Reponse Trancher(Demande d)
    {
        var (id, oui) = Lu.Lire(d.Corps, o => (o.Texte("id"), o.Si("same", v => v.GetBoolean())));
        lock (verrou)
        {
            if (medias.GetValueOrDefault(id) is not { } fichier || disque.Voir(fichier) is not { Dossier: false } vu) throw new Refus(404, Tr("Fichier introuvable.", "File not found."));
            Element e = new(Path.GetFileName(fichier), Path.GetDirectoryName(fichier)!, "video", vu.Taille, 0);
            if (oui && douteux.TryGetValue(e.Cle, out var s)) Reprendre(e, new(s.Nom, Path.GetDirectoryName(s.Chemin)!, "video", s.Taille, 0), false);
            douteux.Remove(e.Cle);
            apart[e.Cle] = true;
            GarderReglages();
        }
        return Fait(() => { });
    }

    void RangerEmpreintes(List<Element> tout)
    {
        var utiles = tout.Select(CleVignette).ToHashSet();
        foreach (var f in disque.Lister(Empreintes).Where(f => !utiles.Contains(f.Nom)))
            try { disque.Effacer(Path.Combine(Empreintes, f.Nom)); } catch (IOException) { } // elle partira une autre fois
    }
}
