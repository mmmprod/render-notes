using static Annoter.Langue;

namespace Annoter;

/// Le ménage : à quoi sert chaque image, lu dans les textes et les projets des mêmes dossiers.
/// Tout va à la Corbeille, sauf ce que la personne efface pour de bon, après l'avertissement.
public sealed partial class Noyau
{
    sealed record Lecture(long Taille, long Modifie, IReadOnlyCollection<Citations.Citee> Citees, bool Ratee);
    readonly record struct Emploi(string Parent, Element Texte);
    sealed record Rangee(Element Element, string Raison, bool Tenue); // tenue : elle ne part pas avec un dossier entier

    readonly Lock unSeul = new(); // un seul ménage à la fois
    Dictionary<string, Lecture>? lectures; // texte -> ce qu'il cite ; gardé d'un lancement à l'autre
    int prepare; // 1 dès que la lecture des textes est lancée d'avance
    Dictionary<string, List<Rangee>> groupes = []; // dossier d'images -> ses images

    string Gardees => Path.Combine(Path.GetDirectoryName(reglages)!, "citations");
    const string Format = "citations 1"; // à changer si Citations.Lire trouve autre chose qu'avant

    Dictionary<string, Lecture> Reprendre()
    {
        var l = new Dictionary<string, Lecture>();
        try
        {
            using var r = new BinaryReader(new MemoryStream(Contenu(Gardees)));
            if (r.ReadString() != Format) return l;
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                var chemin = r.ReadString();
                long taille = r.ReadInt64(), modifie = r.ReadInt64();
                var citees = new Citations.Citee[r.ReadInt32()];
                for (int i = 0; i < citees.Length; i++) citees[i] = new(r.ReadString(), r.ReadString());
                l[chemin] = new(taille, modifie, citees, false);
            }
            return l;
        }
        catch (Exception) { return []; } // première fois, ou fichier abîmé : tout se relit
    }

    void Garder()
    {
        var m = new MemoryStream();
        using (var w = new BinaryWriter(m))
        {
            var bonnes = lectures!.Where(l => !l.Value.Ratee).ToList();
            w.Write(Format);
            w.Write(bonnes.Count);
            foreach (var (chemin, l) in bonnes)
            {
                w.Write(chemin); w.Write(l.Taille); w.Write(l.Modifie); w.Write(l.Citees.Count);
                foreach (var c in l.Citees) { w.Write(c.Nom); w.Write(c.Parent); }
            }
        }
        try { disque.Ecrire(Gardees, m.ToArray()); } catch (IOException) { } // rien de perdu : ce sera relu au prochain lancement
    }

    /// Dès que la liste est montrée : les textes sont lus d'avance, pour que « Jeter » réponde vite.
    void Preparer()
    {
        lock (unSeul)
        {
            var tout = ToutVoir(out var coupe);
            Citer(tout.FindAll(e => e.Genre == ""), coupe, out _, new() { MaxDegreeOfParallelism = ensemble.MaxDegreeOfParallelism / 2 }); // l'écran garde l'autre moitié
        }
    }

    /// Lit tous les textes (ensuite, ceux qui ont changé seulement) et rend l'index des noms cités.
    Dictionary<string, List<Emploi>> Citer(List<Element> textes, bool coupe, out List<string> rates, ParallelOptions? allure = null)
    {
        var lectures = this.lectures ??= Reprendre();
        var aLire = textes.Where(t => !(lectures.TryGetValue(t.Chemin, out var l) && !l.Ratee && l.Taille == t.Taille && l.Modifie == t.Modifie)).ToList();
        Parallel.ForEach(aLire, allure ?? ensemble, t =>
        {
            Lecture l;
            try { using var s = disque.Ouvrir(t.Chemin); l = new(t.Taille, t.Modifie, Citations.Lire(s), false); }
            catch (Exception) { l = new(t.Taille, t.Modifie, [], true); } // fichier tenu, abîmé ou illisible : l'écran le dit
            lock (lectures) lectures[t.Chemin] = l;
        });
        if (!coupe && lectures.Count > textes.Count) // textes effacés depuis
        {
            var la = textes.Select(t => t.Chemin).ToHashSet();
            foreach (var p in lectures.Keys.Where(p => !la.Contains(p)).ToList()) lectures.Remove(p);
        }
        if (aLire.Any(t => !lectures[t.Chemin].Ratee)) Garder();
        var index = new Dictionary<string, List<Emploi>>();
        foreach (var t in textes)
            foreach (var c in lectures[t.Chemin].Citees)
            {
                if (!index.TryGetValue(c.Nom, out var l)) index[c.Nom] = l = [];
                l.Add(new(c.Parent, t));
            }
        rates = [.. textes.Where(t => lectures[t.Chemin].Ratee).Select(t => t.Chemin)];
        return index;
    }

    /// Où une image est citée : là où elle sert vraiment, et ailleurs.
    static (string Fort, string Faible) Employee(Dictionary<string, List<Emploi>> index, string chemin)
    {
        string dossier = Path.GetDirectoryName(chemin)!.ToLowerInvariant(), fort = "", faible = "";
        foreach (var (parent, t) in index.GetValueOrDefault(Path.GetFileName(chemin).ToLowerInvariant()) ?? [])
        {
            var d = t.Dossier.ToLowerInvariant();
            if (parent != "" ? !Citations.FinitPar(parent, Path.GetFileName(dossier))
                : dossier != d && !dossier.StartsWith(Path.TrimEndingDirectorySeparator(d) + Path.DirectorySeparatorChar, StringComparison.Ordinal)) continue;
            if (Citations.EstTravail(t.Nom)) { if (fort == "") fort = t.Chemin; }
            else if (faible == "") faible = t.Chemin;
        }
        return (fort, faible);
    }

    /// Les fichiers qui portent des notes, un brouillon ou des étoiles, par nom et taille.
    HashSet<string> Notees()
    {
        string? n;
        lock (verrou) n = notes;
        return n == null ? [] : [.. Rendus(n).Where(x => x.Rendu.Traite).Select(x => Path.GetFileName(x.Rendu.Fichier) + x.Rendu.Taille)];
    }

    List<Element> ToutVoir(out bool coupe)
    {
        string? n;
        lock (verrou) n = notes;
        return Parcourir(n, 12, 90, out coupe);
    }

    Reponse Menage()
    {
        lock (unSeul)
        {
            var tout = ToutVoir(out var coupe);
            var textes = tout.FindAll(e => e.Genre == "");
            var index = Citer(textes, coupe, out var rates);
            var notees = Notees();
            Rangee Juger(Element e)
            {
                if (notees.Contains(e.Cle)) return new(e, Tr("a tes notes", "has your notes"), true);
                var (fort, faible) = Employee(index, e.Chemin);
                return fort != "" ? new(e, Tr("sert dans ", "used in ") + Path.GetFileName(fort), true) : new(e, faible == "" ? "" : Tr("citée dans ", "mentioned in ") + Path.GetFileName(faible), false);
            }
            var recent = DateTimeOffset.UtcNow.AddDays(-14).ToUnixTimeSeconds();
            var l = tout.Where(e => e.Genre == "image").GroupBy(e => e.Dossier).Select(g =>
            {
                var images = g.OrderBy(e => e.Nom, StringComparer.Ordinal).Select(Juger).ToList();
                var tenues = images.FindAll(r => r.Tenue);
                var citee = images.FindLast(r => !r.Tenue && r.Raison != "");
                var modifie = Math.Max(g.Max(e => e.Modifie), disque.Voir(g.Key) is { } v ? Secondes(v.Modifie) : 0);
                var raison = tenues.Count == 1 ? Tr("Une image ", "One image ") + tenues[0].Raison + Tr(" : gardée", ": kept")
                    : tenues.Count > 1 ? tenues.Count + Tr(" images gardées : la dernière ", " images kept: the last one ") + tenues[^1].Raison
                    : citee != null ? Tr("Au moins une image ", "At least one image ") + citee.Raison
                    : modifie > recent ? Tr("Dossier touché il y a moins de 14 jours", "Folder changed less than 14 days ago")
                    : images.Count < 20 ? Tr("Citées nulle part", "Mentioned nowhere")
                    : coupe ? Tr("Tous tes dossiers n'ont pas pu être lus", "Not all your folders could be read") : "";
                return (Id: Identifiant(g.Key), Dossier: g.Key, Images: images, Taille: g.Sum(e => e.Taille), Modifie: modifie, Tenues: tenues.Count, Raison: raison);
            }).OrderByDescending(g => g.Taille).ToList();
            lock (verrou) groupes = l.ToDictionary(g => g.Id, g => g.Images);
            return Json(j =>
            {
                j.Cle("groups").Liste(l, g => j.Objet(() =>
                {
                    int n = g.Images.Count;
                    j.Cle("id").Texte(g.Id); j.Cle("dir").Texte(Court(g.Dossier)); j.Cle("n").Entier(n); j.Cle("size").Entier(g.Taille); j.Cle("mod").Entier(g.Modifie);
                    j.Cle("held").Entier(g.Tenues); j.Cle("reason").Texte(g.Raison); j.Cle("safe").Oui(g.Raison == "");
                    j.Cle("seen").Liste(new[] { 0, n / 2, n - 1 }.Distinct(), i => j.Texte(Inscrire(g.Images[i].Element.Chemin))); // trois vignettes
                }));
                j.Cle("cut").Oui(coupe); j.Cle("texts").Entier(textes.Count); j.Cle("bad").Liste(rates, p => j.Texte(Court(p)));
            });
        }
    }

    Reponse Groupe(Demande d)
    {
        List<Rangee> l;
        lock (verrou) l = groupes.GetValueOrDefault(Arg(d, "id")) ?? [];
        var j = new Json();
        j.Liste(l, r => j.Objet(() =>
        {
            var e = r.Element;
            j.Cle("id").Texte(Inscrire(e.Chemin)); j.Cle("name").Texte(e.Nom); j.Cle("size").Entier(e.Taille);
            if (r.Raison != "") j.Cle("reason").Texte(r.Raison);
            if (r.Tenue) j.Cle("hold").Oui(true);
        }));
        return new(200, "application/json; charset=utf-8", j.Octets());
    }

    sealed record Emplois(List<string> Raisons, bool Notee, List<string> Copies);

    /// Avant de jeter depuis la liste : où chaque fichier sert. Un seul tour des dossiers pour tous.
    List<Emplois> OuServent(List<(string Fichier, long Taille)> l, out bool partiel)
    {
        lock (unSeul)
        {
            var tout = ToutVoir(out var coupe);
            var index = Citer(tout.FindAll(x => x.Genre == ""), coupe, out var rates);
            var notees = Notees();
            partiel = coupe || rates.Count > 0;
            return [.. l.Select(f =>
            {
                var raisons = new List<string>();
                bool notee = notees.Contains(Path.GetFileName(f.Fichier) + f.Taille);
                if (notee) raisons.Add(Tr("a tes notes", "has your notes"));
                var copies = Copies(f.Fichier, f.Taille, tout); // la copie de l'app et l'originale comptent ensemble
                foreach (var p in copies)
                {
                    var (fort, faible) = Employee(index, p);
                    raisons.AddRange(new[] { fort, faible }.Where(x => x != "").Select(x => Tr("sert dans ", "used in ") + Court(x)));
                }
                return new Emplois(raisons, notee, copies);
            })];
        }
    }

    void Ecrire(Json j, Emplois u)
    {
        j.Cle("reasons").Liste(u.Raisons.Take(4), r => j.Texte(r)); j.Cle("copies").Entier(u.Copies.Count); j.Cle("noted").Oui(u.Notee);
        j.Cle("files").Liste(u.Copies, p => j.Objet(() => { j.Cle("id").Texte(Inscrire(p)); j.Cle("path").Texte(p); }));
    }

    Reponse Usage(Demande d)
    {
        string? fichier;
        lock (verrou) fichier = medias.GetValueOrDefault(Arg(d, "id"));
        if (fichier == null || disque.Voir(fichier) is not { } e) throw new Refus(404, Tr("Fichier introuvable.", "File not found."));
        var u = OuServent([(fichier, e.Taille)], out var partiel)[0];
        return Json(j => { Ecrire(j, u); j.Cle("partial").Oui(partiel); });
    }

    /// Plusieurs à la fois ; un fichier disparu entre-temps manque dans la réponse.
    Reponse Usages(Demande d)
    {
        var ids = Lu.Lire(d.Corps, o => o.Liste("ids", v => v.GetString() ?? "")) ?? [];
        var l = new List<(string Id, string Fichier, long Taille)>();
        foreach (var id in ids)
        {
            string? f;
            lock (verrou) f = medias.GetValueOrDefault(id);
            if (f != null && disque.Voir(f) is { } e) l.Add((id, f, e.Taille));
        }
        var u = OuServent([.. l.Select(x => (x.Fichier, x.Taille))], out var partiel);
        return Json(j => { j.Cle("items").Liste(l.Zip(u), x => j.Objet(() => { j.Cle("id").Texte(x.First.Id); Ecrire(j, x.Second); })); j.Cle("partial").Oui(partiel); });
    }

    /// Le fichier, et son original quand l'app en a rangé une copie avec les notes.
    List<string> Copies(string fichier, long taille, List<Element> tout)
    {
        lock (verrou) if (notes == null || !Dans(notes, fichier)) return [fichier];
        return [fichier, .. tout.Where(e => e.Chemin != fichier && e.Taille == taille && e.Nom == Path.GetFileName(fichier)).Select(e => e.Chemin)];
    }

    /// Au-delà de ce que garde la Corbeille, Windows efface pour de bon sans le dire : l'app refuse avant.
    void TientDansLaCorbeille(List<string> l)
    {
        long place = l.DistinctBy(p => Path.GetPathRoot(p)).Min(disque.PlaceCorbeille), total = l.Sum(p => disque.Voir(p)?.Taille ?? 0);
        if (total > place) throw new Refus(409, place == 0 ? Tr("Rien n'est parti : la Corbeille de Windows ne garde rien sur ce disque, ce serait effacé pour de bon.", "Nothing was discarded: the Windows Recycle Bin keeps nothing on this disk, it would be deleted for good.")
            : Tr("Rien n'est parti : c'est trop gros pour la Corbeille de Windows (", "Nothing was discarded: it is too large for the Windows Recycle Bin (") + (total >> 20) + Tr(" Mo, elle en garde ", " MB, it keeps ") + (place >> 20) + Tr("), ce serait effacé pour de bon.", "), it would be deleted for good."));
    }

    Reponse Jeter(Demande d)
    {
        var q = Lu.Lire(d.Corps, o => (Ids: o.Liste("ids", v => v.GetString() ?? "") ?? [], Groupe: o.Texte("group"), Jumelles: o.Si("twins", v => v.GetBoolean()), PourDeBon: o.Si("forever", v => v.GetBoolean())));
        List<string> l;
        lock (verrou) l = [.. q.Ids.Select(i => medias.GetValueOrDefault(i)).OfType<string>(), .. (groupes.GetValueOrDefault(q.Groupe) ?? []).Where(r => !r.Tenue).Select(r => r.Element.Chemin)];
        if (q.Jumelles && l.Count == 1 && disque.Voir(l[0]) is { } e) l = Copies(l[0], e.Taille, ToutVoir(out _));
        l = l.FindAll(p => Genres.De(p) != "" && disque.Voir(p) is { Dossier: false });
        if (l.Count == 0) throw new Refus(404, Tr("Rien à jeter : ces fichiers ne sont plus là.", "Nothing to discard: these files are gone."));
        if (!q.PourDeBon) TientDansLaCorbeille(l);
        var cles = l.ToDictionary(p => p, p => Path.GetFileName(p) + disque.Voir(p)?.Taille);
        var erreur = "";
        foreach (var p in l) try { if (q.PourDeBon) disque.Effacer(p); else disque.Jeter(p); } catch (IOException x) { erreur = x.Message; } // un fichier tenu n'arrête pas les autres
        var enleves = l.Where(p => disque.Voir(p) == null).ToHashSet();
        lock (verrou)
        {
            foreach (var g in groupes.Values) g.RemoveAll(r => enleves.Contains(r.Element.Chemin));
            var jetees = enleves.Select(p => cles[p]).ToHashSet();
            if (Oublier(r => jetees.Contains(Path.GetFileName(r.Fichier) + r.Taille))) GarderReglages();
        }
        if (erreur == "" && enleves.Count < l.Count) erreur = Tr("Windows a laissé en place les autres : ils sont peut-être ouverts dans un autre programme.", "Windows left the others in place: they may be open in another program.");
        return Json(j => { j.Cle("gone").Entier(enleves.Count); j.Cle("asked").Entier(l.Count); j.Cle("error").Texte(erreur); });
    }
}
