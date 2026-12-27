using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using static Annoter.Langue;

namespace Annoter;

/// Ce que l'écran demande, et ce que l'app lui répond. Aucun réseau : la page parle à l'app, dans la même fenêtre.
public sealed record Demande(string Methode, string Chemin, string Requete, string? Plage, byte[] Corps);
public sealed record Reponse(int Code, string Type, byte[] Corps, string? Plage = null);

/// Tout ce que l'app sait faire, sans rien de Windows : `disque` écrit et lit, `fenetres` ouvre celles
/// de Windows, `reglages` est le fichier où l'app garde ses réglages.
public sealed partial class Noyau
{
    const string Version = "2.9.5";
    const int Morceau = 2 << 20; // l'écran web lit chaque réponse d'un bloc : une vidéo part par morceaux

    static readonly byte[] page = Ressource("index.html");
    static readonly byte[] pageFrancaise = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(page).Replace("<html lang=\"en\">", "<html lang=\"fr\">"));
    readonly Lock verrou = new();
    readonly IDisque disque;
    readonly IFenetres fenetres;
    readonly string reglages, maison;
    readonly Dictionary<string, string> medias = [], dossiers = []; // identifiant -> fichier ; identifiant -> dossier de ses notes
    string? notes;
    List<string> lieux = [];
    (string Fichier, int Image) dernier = ("", 0); // le rendu ouvert et l'image affichée : l'app y revient au lancement
    readonly SortedDictionary<string, bool> replies = new(StringComparer.Ordinal), vus = new(StringComparer.Ordinal), partis = new(StringComparer.Ordinal); // partis : rendus notés que la personne a jetés ; leurs notes restent, la liste ne les montre plus

    /// `Notes` : seulement si le fichier n'est plus là ; le dossier où ses notes l'attendent.
    sealed record Element(string Nom, string Dossier, string Genre, long Taille, long Modifie, string? Notes = null)
    {
        public string Chemin => Path.Combine(Dossier, Nom);
        public string Cle => Nom + Taille;
    }

    sealed class Refus(int code, string message) : Exception(message) { public int Code => code; }

    public Noyau(IDisque disque, string reglages, string maison, IFenetres fenetres)
    {
        (this.disque, this.reglages, this.maison, this.fenetres) = (disque, reglages, maison, fenetres);
        try
        {
            Lu.Lire(Contenu(reglages), o =>
            {
                notes = o.Si("notes", v => v.GetString());
                Francais = o.Texte("lang") == "fr";
                memes = !o.A("same", out var m) || m.GetBoolean();
                lieux = o.Liste("places", v => v.GetString() ?? "") ?? [];
                if (o.A("last", out var ici)) dernier = Place(ici); // absent des réglages de la 2.0
                foreach (var (d, k) in new[] { (replies, "folded"), (vus, "seen"), (partis, "thrown"), (apart, "apart") })
                    if (o.A(k, out var v)) foreach (var p in v.EnumerateObject()) d[p.Name] = p.Value.GetBoolean();
                return 0;
            });
        }
        catch (IOException) { } // premier lancement
        catch (InvalidDataException) { } // réglages abîmés : on repart de zéro, les notes n'y sont pas
    }

    static (string, int) Place(JsonElement o) => (o.Texte("path"), o.Entier("frame"));

    static byte[] Ressource(string nom)
    {
        using var s = typeof(Noyau).Assembly.GetManifestResourceStream(nom)!;
        var b = new byte[s.Length];
        s.ReadExactly(b);
        return b;
    }

    public Reponse Repondre(Demande d)
    {
        try
        {
            var morceaux = d.Chemin.Split('/', 4);
            return (d.Methode, d.Chemin) switch
            {
                ("GET", "/") => new(200, "text/html; charset=utf-8", Francais ? pageFrancaise : page),
                ("GET", "/api/ping") => new(200, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("annoter " + Version)),
                ("GET", "/api/live") => new(204, "text/event-stream", []), // une seule fenêtre : rien à prévenir
                ("GET", "/api/recents") => Recents(d),
                ("GET", "/api/settings") => Reglages(),
                ("POST", "/api/settings") => Regler(d),
                ("POST", "/api/folder") => Json(j => j.Cle("path").Texte(fenetres.Dossier() ?? "")),
                ("POST", "/api/open") => Ouvrir(d),
                ("POST", "/api/save") => Enregistrer(d),
                ("POST", "/api/image") => Image(d),
                ("POST", "/api/vignette") => GarderVignette(d),
                ("GET", "/api/index") => IndexDe(d),
                ("GET", "/api/menage") => Menage(),
                ("GET", "/api/menage/dossier") => Groupe(d),
                ("GET", "/api/usage") => Usage(d),
                ("POST", "/api/usage") => Usages(d),
                ("POST", "/api/throw") => Jeter(d),
                ("POST", "/api/bin") => Fait(fenetres.MontrerCorbeille),
                ("POST", "/api/reveal") => Fait(() => fenetres.Montrer(AMontrer(d), [])),
                ("POST", "/api/show") => OuvrirDossiers(d),
                ("POST", "/api/rename") => Renommer(d),
                ("POST", "/api/copy") => Copier(d),
                ("POST", "/api/paste") => Coller(d),
                ("POST", "/api/sizes") => Mesurer(d),
                ("POST", "/api/same") => Memes(),
                ("POST", "/api/look") => GarderEmpreinte(d),
                ("POST", "/api/decide") => Trancher(d),
                ("GET", _) when morceaux is ["", "media", var id] => Media(d, id),
                ("GET", _) when morceaux is ["", "vignette", var id] => Vignette(id),
                ("GET", _) when morceaux is ["", "image", var id, var nom] => ImageDeNote(id, nom),
                _ => throw new Refus(404, Tr("Demande inconnue.", "Unknown request."))
            };
        }
        catch (Refus e) { return Erreur(e.Code, e.Message); }
        catch (InvalidDataException) { return Erreur(400, Tr("Demande illisible.", "Unreadable request.")); }
        catch (Exception e) { return Erreur(500, e.Message); }
    }

    static Reponse Json(Action<Json> f, int code = 200) { var j = new Json(); j.Objet(() => f(j)); return new(code, "application/json; charset=utf-8", j.Octets()); }
    static Reponse Fait(Action f) { f(); return new(200, "application/json; charset=utf-8", "true"u8.ToArray()); }
    static Reponse Erreur(int code, string message) => Json(j => j.Cle("error").Texte(message), code);

    static string Arg(Demande d, string nom)
    {
        foreach (var p in d.Requete.TrimStart('?').Split('&'))
            if (p.StartsWith(nom + "=", StringComparison.Ordinal)) return Uri.UnescapeDataString(p[(nom.Length + 1)..]);
        return "";
    }

    byte[] Contenu(string fichier)
    {
        using var s = disque.Ouvrir(fichier);
        var b = new byte[s.Length];
        s.ReadExactly(b);
        return b;
    }

    static string Maintenant => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    // ---------- réglages ----------

    /// Le dossier des notes : dans le premier dossier que la personne a donné. C'est là que Claude les lit.
    string Notes => notes ?? throw new Refus(409, Tr("Ajoute d'abord un dossier dans « Réglages » : c'est là que l'app range tes notes.", "First add a folder in “Settings”: that is where the app keeps your notes."));

    Reponse Reglages(string avis = "")
    {
        lock (verrou) return Json(j =>
        {
            j.Cle("notes").Texte(notes ?? Tr("Pas encore choisi", "Not chosen yet")); j.Cle("places").Liste(lieux, p => j.Texte(p)); j.Cle("chosen").Oui(false);
            j.Cle("folded").Objet(() => { foreach (var (k, v) in replies) j.Cle(k).Oui(v); }); j.Cle("warn").Texte(avis);
            if (!memes) j.Cle("same").Oui(false);
            if (dernier.Fichier != "" && disque.Voir(dernier.Fichier) is { Dossier: false }) j.Cle("last").Objet(() => { j.Cle("path").Texte(dernier.Fichier); j.Cle("frame").Entier(dernier.Image); });
        });
    }

    Reponse Regler(Demande d)
    {
        var q = Lu.Lire(d.Corps, o => (Notes: o.Si("notes", v => v.GetString()), Lieux: o.Liste("places", v => v.GetString() ?? ""),
            Plis: o.Si("folded", v => v.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetBoolean())), Dernier: o.Si("last", v => ((string, int)?)Place(v)), Retire: o.Texte("hide"), Langue: o.Texte("lang"), Memes: o.Si("same", v => (bool?)v.GetBoolean())));
        var avis = "";
        lock (verrou)
        {
            if (q.Notes is { } n) avis = ChangerNotes(n);
            if (q.Lieux is { } l)
            {
                if (l.Find(p => disque.Voir(p) is not { Dossier: true }) is { } absent) throw new Refus(409, Tr("Dossier introuvable : ", "Folder not found: ") + absent);
                if (lieux.Exists(a => !l.Exists(b => Dans(b, a)))) avis = Tr("Les rendus qui ne sont que dans l'ancien dossier ne s'affichent plus. Leurs notes sont gardées : elles reviennent si tu remets ce dossier.", "Renders that are only in the previous folder no longer show. Their notes are kept: they come back if you add that folder again.");
                else if (l.Find(a => !lieux.Contains(a) && lieux.Exists(b => Dans(b, a))) is { } dedans && lieux.Find(b => Dans(b, dedans)) is { } tout)
                    avis = Tr($"Ce dossier est déjà dans {tout}, que l'app regarde en entier. Pour ne voir que lui, retire {tout}.", $"This folder is already inside {tout}, which the app looks through entirely. To see only this one, remove {tout}.");
                lieux = l;
                if (l.Count > 0) notes ??= DansCeDossier(l[0]);
            }
            dernier = q.Dernier ?? dernier;
            memes = q.Memes ?? memes;
            if (q.Notes != null || q.Lieux != null) parcouru = default;
            if (q.Langue is "fr" or "en") Francais = q.Langue == "fr";
            foreach (var (k, v) in q.Plis ?? []) replies[k] = v;
            if (medias.GetValueOrDefault(q.Retire) is { } p && disque.Voir(p) == null) Oublier(r => r.Fichier == p);
            GarderReglages();
            if (q.Notes != null || q.Lieux != null) fenetres.Garder(notes == null ? lieux : [.. lieux, notes]);
        }
        return Reglages(avis);
    }

    static string DansCeDossier(string d) => Path.GetFileName(d).Equals("NOTES_RENDUS", StringComparison.OrdinalIgnoreCase) ? d : Path.Combine(d, "NOTES_RENDUS");

    /// Change le dossier des notes et y emmène celles qui existent. Rend ce que la personne doit savoir, ou rien.
    string ChangerNotes(string vers)
    {
        if (disque.Voir(vers) is not { Dossier: true }) throw new Refus(409, Tr("Dossier introuvable : ", "Folder not found: ") + vers);
        vers = DansCeDossier(Path.TrimEndingDirectorySeparator(vers));
        var de = notes;
        if (de != null && vers.Equals(de, StringComparison.OrdinalIgnoreCase)) return "";
        if (de != null && Dans(de, vers)) throw new Refus(409, Tr("Choisis un dossier en dehors de celui des notes actuelles.", "Choose a folder outside the current notes folder."));
        try { disque.CreerDossier(vers); } catch (IOException e) { throw new Refus(409, Tr("Impossible d'écrire dans ce dossier : ", "Cannot write in this folder: ") + e.Message); }
        var faits = new List<(string De, string Vers, Rendu Rendu)>();
        bool copie = false;
        foreach (var (a, r) in de == null ? [] : Rendus(de).ToList())
        {
            var b = Path.Combine(vers, Path.GetFileName(a));
            for (int i = 2; disque.Voir(b) != null; i++) b = Path.Combine(vers, Path.GetFileName(a) + "_" + i);
            try
            {
                try { disque.Deplacer(a, b); } catch (IOException) { copie = true; Copier(a, b); } // autre disque : on copie, l'ancien reste
            }
            catch (IOException e)
            {
                foreach (var f in faits) // retour à l'état de départ
                    try { if (disque.Voir(f.De) == null) disque.Deplacer(f.Vers, f.De); else EffacerCopie(f.Vers); } catch (IOException) { }
                try { if (disque.Voir(a) != null) EffacerCopie(b); } catch (IOException) { }
                throw new Refus(409, Tr("Les notes n'ont pas pu être déplacées, rien n'a changé : ", "The notes could not be moved, nothing has changed: ") + e.Message);
            }
            faits.Add((a, b, r));
        }
        notes = vers;
        GarderReglages();
        dossiers.Clear();
        string Suivre(string p) => faits.Find(f => p.StartsWith(f.De + Path.DirectorySeparatorChar, StringComparison.Ordinal)) is { De: not null } f ? f.Vers + p[f.De.Length..] : p;
        foreach (var (_, b, r) in faits)
        {
            r.Fichier = Suivre(r.Fichier);
            foreach (var n in (r.Notes ?? []).Append(r.Brouillon)) if (n?.Raccord is { } c) c.Fichier = Suivre(c.Fichier);
            Noter(b, r, false);
        }
        Indexer();
        if (de != null) disque.Ecrire(Path.Combine(de, "INDEX.md"), Encoding.UTF8.GetBytes(Tr("# Notes déplacées\n\nLes notes sont maintenant dans : ", "# Notes moved\n\nThe notes are now in: ") + vers + Tr("\nPour Claude : lire INDEX.md dans ce dossier-là.\n", "\nFor Claude: read INDEX.md in that folder.\n")));
        return copie ? Tr("Tes notes ont été copiées dans le nouveau dossier. L'ancien est resté en place, l'app ne s'en sert plus.", "Your notes were copied to the new folder. The old one is still there, the app no longer uses it.") : "";
    }

    void Copier(string a, string b)
    {
        if (disque.Voir(a) is { Dossier: true })
        {
            disque.CreerDossier(b);
            foreach (var e in disque.Lister(a)) Copier(Path.Combine(a, e.Nom), Path.Combine(b, e.Nom));
            return;
        }
        using var de = disque.Ouvrir(a);
        using var vers = disque.Creer(b);
        de.CopyTo(vers, 1 << 20);
    }

    /// Défait une copie que l'app vient de faire ; l'original est toujours là.
    void EffacerCopie(string b)
    {
        foreach (var e in disque.Lister(b)) if (e.Dossier) EffacerCopie(Path.Combine(b, e.Nom)); else disque.Effacer(Path.Combine(b, e.Nom));
        if (disque.Voir(b) != null) disque.EffacerDossier(b);
    }

    /// Ces rendus-là ne reviennent plus dans la liste, sauf si leur fichier revient. Leurs notes ne bougent pas.
    bool Oublier(Predicate<Rendu> lesquels)
    {
        int avant = partis.Count;
        foreach (var (_, r) in notes == null ? [] : Rendus(notes)) if (r.Traite && lesquels(r)) partis[Path.GetFileName(r.Fichier) + r.Taille] = true;
        return partis.Count > avant;
    }

    void GarderReglages()
    {
        var j = new Json(true);
        void Table(string nom, SortedDictionary<string, bool> t) { if (t.Count > 0) j.Cle(nom).Objet(() => { foreach (var (k, v) in t) j.Cle(k).Oui(v); }); }
        j.Objet(() => { j.Cle("lang").Texte(Tr("fr", "en")); if (notes != null) j.Cle("notes").Texte(notes); if (lieux.Count > 0) j.Cle("places").Liste(lieux, p => j.Texte(p)); Table("folded", replies); Table("seen", vus); Table("thrown", partis); Table("apart", apart); if (!memes) j.Cle("same").Oui(false);
            if (dernier.Fichier != "") j.Cle("last").Objet(() => { j.Cle("path").Texte(dernier.Fichier); j.Cle("frame").Entier(dernier.Image); }); });
        disque.Ecrire(reglages, j.Octets());
    }

    // ---------- accueil ----------

    static string Identifiant(string chemin) => Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(chemin.ToLowerInvariant())).AsSpan(0, 8));

    string Inscrire(string chemin)
    {
        var id = Identifiant(chemin);
        lock (verrou) medias[id] = chemin;
        return id;
    }

    static long Secondes(DateTime d) => new DateTimeOffset(d).ToUnixTimeSeconds();

    /// Un chemin lisible, sans le début commun à tout.
    string Court(string p) => maison != "" && Dans(maison, p) ? Path.GetRelativePath(maison, p) : p;

    static bool Dans(string dossier, string p)
    {
        var r = Path.GetRelativePath(dossier, p);
        return !Path.IsPathRooted(r) && r != ".." && !r.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    // Attendre le disque et lire se font à plusieurs, selon les cœurs du processeur.
    static readonly ParallelOptions ensemble = new() { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 4, 16) };

    /// Ce que contiennent les dossiers donnés, les plus proches d'abord : images, vidéos, et textes, sans genre.
    List<Element> Parcourir(string? sauf, int profondeur, int secondes, out bool coupe)
    {
        var l = new List<Element>();
        var file = new Queue<(string P, int N)>();
        lock (verrou) foreach (var p in lieux) file.Enqueue((Path.TrimEndingDirectorySeparator(p), 0));
        var deja = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (sauf != null) deja.Add(sauf);
        var debut = Stopwatch.GetTimestamp();
        while (file.Count > 0 && Stopwatch.GetElapsedTime(debut).TotalSeconds < secondes)
        {
            // cent dossiers lus à la fois, puis rangés dans l'ordre : la liste est la même que lue un par un
            var cent = new List<(string P, int N)>();
            while (cent.Count < 100 && file.TryDequeue(out var x)) if (deja.Add(x.P)) cent.Add(x);
            var lus = new List<Entree>[cent.Count];
            Parallel.For(0, lus.Length, ensemble, i => lus[i] = disque.Lister(cent[i].P));
            foreach (var ((p, n), entrees) in cent.Zip(lus))
            {
                if (entrees.Count(e => e.Nom is "notes.json" or "NOTES.md" or "images") == 3) continue; // un ancien dossier de notes de l'app
                foreach (var e in entrees)
                    if (e.Dossier)
                    {
                        if (n < profondeur && e.Nom != "node_modules" && !e.Nom.StartsWith('.') && !e.Nom.StartsWith("_to_delete", StringComparison.Ordinal)) file.Enqueue((Path.Combine(p, e.Nom), n + 1));
                    }
                    else if (e.Taille > 0 && Genres.De(e.Nom) is var g && (g != "" || Citations.EstTexte(e.Nom))) l.Add(new(e.Nom, p, g, e.Taille, Secondes(e.Modifie)));
            }
        }
        coupe = file.Count > 0;
        return l;
    }

    /// Les rendus de l'accueil, du plus récent au plus ancien, et le nombre de notes de chacun.
    /// `relire` : non, si le disque a été parcouru à l'instant pour l'écran ; les notes, elles, sont toujours relues.
    List<Element> Trouver(out bool coupe, out Dictionary<string, Rendu> comptes, bool relire = true)
    {
        string? n;
        lock (verrou) n = notes;
        var l = new List<Element>();
        var ranges = new HashSet<string>(); // vidéo chargée : sa copie remplace l'originale dans la liste
        comptes = [];
        var rendus = n == null ? [] : Rendus(n).ToList();
        foreach (var (dossier, r) in rendus)
        {
            var nom = Path.GetFileName(r.Fichier);
            comptes[nom + r.Taille] = r;
            if (Path.GetDirectoryName(r.Fichier) != dossier) continue;
            ranges.Add(nom + r.Taille);
            if (disque.Voir(r.Fichier) is { Taille: > 0 } e) l.Add(new(nom, dossier, Genres.De(nom), e.Taille, Secondes(e.Modifie)));
        }
        (List<Element> Tout, bool Coupe) vu;
        lock (verrou) vu = parcouru;
        if (relire || vu.Tout == null) { vu.Tout = Parcourir(n, 7, 5, out vu.Coupe); lock (verrou) parcouru = vu; }
        coupe = vu.Coupe;
        l.AddRange(vu.Tout.Where(e => e.Genre != "" && !ranges.Contains(e.Cle)));
        // Un rendu noté d'un dossier regardé ne disparaît jamais de la liste, même rangé trop profond, effacé, ou sur un disque débranché.
        // Celui d'un dossier que la personne a retiré n'y est plus ; ses notes restent, et reviennent avec le dossier.
        var la = l.Select(e => e.Cle).ToHashSet();
        List<string> regardes;
        lock (verrou) regardes = lieux;
        foreach (var (dossier, r) in rendus)
        {
            var nom = Path.GetFileName(r.Fichier);
            lock (verrou) if (partis.ContainsKey(nom + r.Taille)) continue;
            if (!r.Traite || Genres.De(nom) is not { Length: > 0 } genre || !la.Add(nom + r.Taille)) continue;
            var chez = Path.GetDirectoryName(r.Fichier) ?? "";
            if (!regardes.Exists(p => Dans(p, r.Fichier)) && chez != dossier) continue;
            if (disque.Voir(r.Fichier) is { Dossier: false } e && e.Taille == r.Taille) l.Add(new(nom, chez, genre, e.Taille, Secondes(e.Modifie)));
            else l.Add(new(nom, chez, genre, r.Taille, DateTime.TryParseExact(r.Change, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var quand) ? Secondes(quand) : 0, dossier));
        }
        return [.. l.OrderByDescending(e => e.Modifie)];
    }

    (List<Element> Tout, bool Coupe) parcouru; // le dernier parcours du disque

    /// Tous les dossiers de notes lisibles.
    IEnumerable<(string Dossier, Rendu Rendu)> Rendus(string n)
    {
        foreach (var e in disque.Lister(n))
        {
            if (!e.Dossier) continue;
            var d = Path.Combine(n, e.Nom);
            Rendu r;
            try { r = Rendu.Lire(Contenu(Path.Combine(d, "notes.json"))); } catch (Exception x) when (x is IOException or InvalidDataException) { continue; }
            yield return (d, r);
        }
    }

    Reponse Recents(Demande d)
    {
        var tout = Trouver(out var coupe, out var comptes);
        var pretes = disque.Lister(Vignettes).Where(e => e.Nom.Contains('_')).GroupBy(e => e.Nom[..e.Nom.IndexOf('_')]).ToDictionary(g => g.Key, g => g.First().Nom);
        if (!coupe) RangerVignettes(tout, pretes);
        if (tout.Count > 0 && Interlocked.Exchange(ref prepare, 1) == 0) Task.Run(Preparer);
        // Pour filtrer et classer sans revenir au disque, l'écran a tout ce qu'il lui faut d'un coup : toutes les vidéos, toutes les prises jugées,
        // et assez d'images récentes ; des autres images, leur nombre suffit. Il y en a parfois des dizaines de milliers.
        bool tous = Arg(d, "all") == "1";
        int jugees = tout.Count(e => e.Genre == "image" && comptes.GetValueOrDefault(e.Cle)?.Traite == true);
        return Json(j =>
        {
            foreach (var genre in new[] { "video", "image" })
                // les plus récents, et tous ceux qui sont notés : ceux-là ne passent jamais derrière « Voir plus »
                j.Cle(genre).Liste(tout.Where(e => e.Genre == genre).Where((e, i) => tous && genre == "video" || i < Math.Max(24, int.TryParse(Arg(d, genre), out var n) ? n : 0) + (tous ? jugees : 0) || comptes.GetValueOrDefault(e.Cle)?.Traite == true), e => j.Objet(() =>
                {
                    bool ouvert = comptes.TryGetValue(e.Cle, out var c), vu;
                    lock (verrou) vu = ouvert || vus.ContainsKey(e.Cle);
                    var id = Inscrire(e.Chemin);
                    j.Cle("id").Texte(id); j.Cle("name").Texte(e.Nom); j.Cle("dir").Texte(Court(e.Dossier)); j.Cle("kind").Texte(genre);
                    j.Cle("size").Entier(e.Taille); j.Cle("mod").Entier(e.Modifie); j.Cle("notes").Entier(c?.Notes?.Count ?? 0); j.Cle("seen").Oui(vu); j.Cle("done").Oui(c?.Traite == true);
                    if (c?.Moyenne is { } m) j.Cle("mean").Reel(Math.Round(m * 10, MidpointRounding.AwayFromZero) / 10); // même arrondi que dans NOTES.md
                    if (tous && c?.Etoiles.ToList() is { Count: > 0 } etoiles) j.Cle("stars").Objet(() => { foreach (var (k, n) in etoiles) j.Cle(k).Entier(n); });
                    if (c?.Bilan is { Decision: not "" } g) j.Cle("decision").Texte(g.Decision);
                    if (c?.Bilan is { Vide: false, De: not "" } p) j.Cle("from").Texte(p.De);
                    lock (verrou) if (memes && douteux.TryGetValue(e.Cle, out var autre) && c?.Bilan is not { Vide: false }) j.Cle("maybe").Texte(autre.Nom);
                    if (pretes.GetValueOrDefault(CleVignette(e)) is { } image) { lock (verrou) vignettes[id] = image; j.Cle("thumb").Texte(image[(image.IndexOf('_') + 1)..^4]); }
                    else if (tous && e is { Genre: "video", Notes: null } && Connues(e, out var su)) j.Cle("dim").Texte(Taille(su));
                    if (e.Notes is { } chez)
                    {
                        lock (verrou) dossiers[id] = chez;
                        j.Cle("gone").Texte(disque.Lister(Path.Combine(chez, "images")).Find(f => NomImage.IsMatch(f.Nom)).Nom ?? ""); // une de ses images de note, à la place de la vignette
                    }
                }));
            j.Cle("total").Objet(() => { foreach (var g in tout.GroupBy(e => e.Genre)) j.Cle(g.Key).Entier(g.Count()); });
            j.Cle("rated").Objet(() => { foreach (var g in tout.Where(e => comptes.GetValueOrDefault(e.Cle)?.Traite == true).GroupBy(e => e.Genre)) j.Cle(g.Key).Entier(g.Count()); });
            j.Cle("cut").Oui(coupe);
        });
    }

    readonly Dictionary<string, (int, int, double)?> dimensions = []; // lues une fois par fichier

    bool Connues(Element e, out (int L, int H, double)? su) { lock (verrou) return dimensions.TryGetValue(CleVignette(e), out su); }

    static string Taille((int L, int H, double)? d) => d is { } m ? $"{m.L}x{m.H}" : "";

    /// Les dimensions que l'écran n'a pas encore ; vide pour un fichier où elles ne se lisent pas.
    Reponse Mesurer(Demande d)
    {
        var ids = Lu.Lire(d.Corps, o => o.Liste("ids", v => v.GetString() ?? "")) ?? [];
        var lues = new string[ids.Count];
        Parallel.For(0, lues.Length, ensemble, i =>
        {
            string? f;
            lock (verrou) f = medias.GetValueOrDefault(ids[i]);
            lues[i] = f != null && disque.Voir(f) is { Dossier: false } vu ? Taille(Dimensions(new(Path.GetFileName(f), Path.GetDirectoryName(f)!, "video", vu.Taille, Secondes(vu.Modifie)))) : "";
        });
        return Json(j => { for (int i = 0; i < lues.Length; i++) j.Cle(ids[i]).Texte(lues[i]); });
    }

    (int L, int H, double Duree)? Dimensions(Element e)
    {
        var cle = CleVignette(e);
        if (Connues(e, out var su)) return su;
        (int, int, double)? lu = null;
        try { using var s = disque.Ouvrir(e.Chemin); lu = Mp4.Dimensions(s); } catch (IOException) { return null; } // occupée ailleurs : une autre fois
        lock (verrou) return dimensions[cle] = lu;
    }

    // ---------- vignettes ----------

    // Redessiner vingt-quatre vidéos à chaque retour à la liste demandait de toutes les rouvrir et décoder : dix secondes si elles sont lourdes.
    // L'app garde donc une image de chacune, chez elle, jamais dans les dossiers de la personne.
    readonly Dictionary<string, string> vignettes = []; // identifiant -> image gardée
    string Vignettes => Path.Combine(Path.GetDirectoryName(reglages)!, "vignettes");

    /// Le fichier change, son image aussi : son chemin, sa taille et sa date font le début du nom ; les dimensions de la vidéo, la fin.
    static string CleVignette(Element e) => Identifiant(e.Chemin + "|" + e.Taille + "|" + e.Modifie);

    Reponse GarderVignette(Demande d)
    {
        if (d.Corps is not [0xFF, 0xD8, _, _, ..] || d.Corps.Length > 1 << 20) throw new Refus(400, Tr("Image illisible.", "Unreadable image."));
        if (!int.TryParse(Arg(d, "w"), out var large) || !int.TryParse(Arg(d, "h"), out var haut) || large < 1 || haut < 1) throw new Refus(400, Tr("Image illisible.", "Unreadable image."));
        string id = Arg(d, "id"), fichier;
        lock (verrou) fichier = medias.GetValueOrDefault(id) ?? throw new Refus(404, Tr("Fichier inconnu.", "Unknown file."));
        if (disque.Voir(fichier) is not { Dossier: false } vu) throw new Refus(404, Tr("Fichier introuvable.", "File not found."));
        var nom = $"{CleVignette(new(Path.GetFileName(fichier), Path.GetDirectoryName(fichier)!, "", vu.Taille, Secondes(vu.Modifie)))}_{large}x{haut}.jpg";
        disque.CreerDossier(Vignettes);
        disque.Ecrire(Path.Combine(Vignettes, nom), d.Corps);
        lock (verrou) vignettes[id] = nom;
        return Fait(() => { });
    }

    Reponse Vignette(string id)
    {
        string? nom;
        lock (verrou) nom = vignettes.GetValueOrDefault(id);
        try { return nom == null ? throw new FileNotFoundException() : new(200, "image/jpeg", Contenu(Path.Combine(Vignettes, nom))); }
        catch (FileNotFoundException) { throw new Refus(404, Tr("Image inconnue.", "Unknown image.")); }
    }

    /// Les images des fichiers partis ou changés s'en vont.
    void RangerVignettes(List<Element> tout, Dictionary<string, string> pretes)
    {
        if (pretes.Count == 0) return;
        var utiles = tout.Select(CleVignette).ToHashSet();
        foreach (var (cle, nom) in pretes.Where(p => !utiles.Contains(p.Key)).ToList())
            try { disque.Effacer(Path.Combine(Vignettes, nom)); pretes.Remove(cle); } catch (IOException) { } // elle partira une autre fois
    }

    // ---------- ouvrir un rendu ----------

    /// Retrouve ou choisit le dossier de notes d'un fichier : un dossier par fichier (nom et taille).
    (string Dossier, Rendu Rendu) DossierDe(string fichier, long taille)
    {
        foreach (var d in Places(fichier))
        {
            Rendu r;
            try { r = Rendu.Lire(Contenu(Path.Combine(d, "notes.json"))); }
            catch (FileNotFoundException) when (Rendus(Notes).FirstOrDefault(x => x.Rendu.Taille == taille && Path.GetFileName(x.Rendu.Fichier) == Path.GetFileName(fichier)) is { Dossier: not null } x)
            {
                (var ailleurs, r) = x; // un autre rendu du même nom a été renommé depuis : la place d'avant est vide, les notes sont plus loin
                if (Path.GetDirectoryName(r.Fichier) != ailleurs || disque.Voir(r.Fichier)?.Taille != taille) r.Fichier = fichier;
                return x;
            }
            catch (FileNotFoundException) { return (d, new Rendu { Fichier = fichier, Taille = taille, Genre = Genres.De(fichier), Suite = 1, Notes = [] }); }
            catch (Exception e) when (e is IOException or InvalidDataException) { throw new Refus(500, Tr("notes illisibles dans ", "unreadable notes in ") + d + " : " + e.Message); }
            if (r.Taille != taille || Path.GetFileName(r.Fichier) != Path.GetFileName(fichier)) continue;
            // Même contenu déplacé ailleurs : les notes suivent.
            if (Path.GetDirectoryName(r.Fichier) != d || disque.Voir(r.Fichier)?.Taille != taille) r.Fichier = fichier;
            return (d, r);
        }
        throw new UnreachableException();
    }

    /// Les dossiers de notes possibles pour un fichier, dans l'ordre : son nom, puis « nom_2 », « nom_3 »…
    IEnumerable<string> Places(string fichier)
    {
        var nom = Path.GetFileNameWithoutExtension(fichier).TrimEnd('.', ' ');
        var lettres = nom.EnumerateRunes().ToArray();
        if (lettres.Length > 80) nom = string.Concat(lettres.Take(80)).TrimEnd('.', ' ');
        if (nom == "") nom = "rendu";
        yield return Path.Combine(Notes, nom);
        for (int i = 2; ; i++) yield return Path.Combine(Notes, nom + "_" + i);
    }

    Reponse Ouvrir(Demande d)
    {
        var q = Lu.Lire(d.Corps, o => (Id: o.Texte("id"), Chemin: o.Texte("path"), Fenetre: o.Si("dialog", v => v.GetBoolean()), Depose: o.Si("drop", v => v.GetBoolean())));
        string? fichier = q.Chemin;
        Choisi? choisi = null;
        if (q.Fenetre || q.Depose)
        {
            lock (verrou) _ = Notes; // où ranger la copie : à savoir avant d'ouvrir la fenêtre
            if ((choisi = q.Fenetre ? fenetres.Fichier() : fenetres.Depose()) == null) return Json(j => j.Cle("cancelled").Oui(true));
            fichier = choisi.Chemin;
        }
        else if (q.Id != "") lock (verrou) fichier = medias.GetValueOrDefault(q.Id, "");
        if (Genres.De(fichier) == "") throw new Refus(415, Tr("Ce type de fichier ne s'annote pas ici. Vidéos : mp4, mov, m4v, webm, mkv. Images : png, jpg, webp.", "This type of file cannot be annotated here. Videos: mp4, mov, m4v, webm, mkv. Images: png, jpg, webp."));
        long taille = disque.Voir(fichier) is { Dossier: false } vu ? vu.Taille : choisi?.Taille ?? throw new Refus(410, Absent(fichier));

        string dossier, id, avis = "";
        Rendu r;
        bool copie = false, loin;
        lock (verrou)
        {
            (dossier, r) = DossierDe(fichier, taille);
            fichier = r.Fichier;
            loin = !Dans(Path.GetDirectoryName(Notes)!, fichier) || disque.Voir(fichier) == null;
        }
        if (loin) // Claude ne lit que le dossier qui contient celui des notes : une copie se range à côté d'elles
        {
            bool visible = disque.Voir(fichier) != null;
            try { using var s = visible ? disque.Ouvrir(fichier) : choisi!.Ouvrir(); fichier = GarderCopie(s, Path.GetFileName(fichier), taille); copie = true; }
            catch (IOException e) when (visible) { avis = Tr("La copie n'a pas pu se faire : ", "The copy could not be made: ") + e.Message + Tr(". Tu annotes l'original, et Claude ne pourra peut-être pas l'ouvrir.", ". You are annotating the original, and Claude may not be able to open it."); }
            catch (IOException e) { throw new Refus(500, Tr("La vidéo n'a pas pu être rangée : ", "The video could not be stored: ") + e.Message); }
        }
        lock (verrou)
        {
            if (copie) (dossier, r) = DossierDe(fichier, taille);
            id = Inscrire(fichier);
            dossiers[id] = dossier;
            if (vus.TryAdd(Path.GetFileName(fichier) + taille, true)) GarderReglages();
        }
        Mp4? info = null;
        if (Genres.De(fichier) == "video") try { using var s = disque.Ouvrir(fichier); info = Mp4.Lire(s); } catch (IOException) { }
        return Json(j =>
        {
            j.Cle("id").Texte(id); j.Cle("name").Texte(Path.GetFileName(fichier)); j.Cle("doc").Brut(r.Ecrire(false));
            j.Cle("info"); if (info == null) j.Nul(); else j.Objet(() => { j.Cle("codec").Texte(info.Codec); j.Cle("pts").Liste(info.Instants, x => j.Reel(x)); j.Cle("end").Reel(info.Fin); });
            j.Cle("folder").Texte(dossier); j.Cle("text").Texte(r.Texte(dossier, Presentes(dossier))); j.Cle("warn").Texte(avis); j.Cle("loaded").Oui(copie);
        });
    }

    /// La vidéo d'un rendu noté n'est plus là : ses notes, si, et la personne doit le savoir.
    string Absent(string fichier)
    {
        lock (verrou)
            foreach (var (dossier, r) in notes == null ? [] : Rendus(notes))
                if (r.Fichier == fichier && r.Traite)
                    return Tr("La vidéo ou l'image n'est plus à sa place : ", "The video or picture is no longer there: ") + fichier + Tr(". Tes notes sont gardées dans ", ". Your notes are kept in ") + dossier
                        + Tr(". Remets le fichier, sous le même nom, dans un dossier que l'app regarde : elles reviendront avec lui.", ". Put the file back, under the same name, in a folder the app looks in: they will come back with it.");
        return Tr("Fichier introuvable : ", "File not found: ") + fichier;
    }

    /// Où sont les octets de chaque image : l'écran les décode d'avance, pour défiler sans attendre.
    Reponse IndexDe(Demande d)
    {
        string? fichier;
        lock (verrou) fichier = medias.GetValueOrDefault(Arg(d, "id"));
        if (fichier == null) throw new Refus(404, Tr("Fichier inconnu.", "Unknown file."));
        using var s = disque.Ouvrir(fichier);
        var m = Mp4.Lire(s);
        return Json(j =>
        {
            j.Cle("config").Texte(Convert.ToBase64String(m?.Reglage ?? []));
            j.Cle("samples").Liste(m?.Morceaux, x => j.Liste([x.Ou, x.Taille, x.Rang], v => j.Entier(v)));
            j.Cle("keys").Liste(m?.Entieres, k => j.Entier(k));
        });
    }

    /// Range une copie du rendu à côté de ses notes et l'inscrit aussitôt. L'original n'est pas touché.
    string GarderCopie(Stream source, string nom, long taille)
    {
        string n;
        lock (verrou) n = Notes;
        disque.CreerDossier(n);
        var tmp = Path.Combine(n, "chargement-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var s = disque.Creer(tmp)) source.CopyTo(s, 1 << 20);
            if (disque.Voir(tmp)?.Taille is var t && t != taille) throw new IOException(Tr($"copie incomplète, {t} octets sur {taille}", $"incomplete copy, {t} bytes of {taille}"));
            lock (verrou)
            {
                var (dossier, r) = DossierDe(Path.Combine(n, nom), taille);
                r.Fichier = Path.Combine(dossier, nom);
                r.Change = Maintenant;
                disque.CreerDossier(dossier);
                if (disque.Voir(r.Fichier) != null) disque.Effacer(r.Fichier);
                disque.Deplacer(tmp, r.Fichier);
                Noter(dossier, r);
                return r.Fichier;
            }
        }
        catch { try { if (disque.Voir(tmp) != null) disque.Effacer(tmp); } catch (IOException) { } throw; }
    }

    string AMontrer(Demande d) { lock (verrou) return dossiers.GetValueOrDefault(Arg(d, "id")) is { } p && disque.Voir(p) != null ? p : Notes; }

    // ---------- enregistrer ----------

    HashSet<string> Presentes(string dossier) => [.. disque.Lister(Path.Combine(dossier, "images")).Select(e => e.Nom)];

    string DossierOuvert(Demande d) => dossiers.GetValueOrDefault(Arg(d, "id")) ?? throw new Refus(404, Tr("Rendu inconnu, rouvre-le.", "Unknown render, open it again."));

    [GeneratedRegex(@"\AN([0-9]{2,5})_F[0-9]{4,7}_(note|zoom|brut|raccord|avant|zoomavant)\.jpg\z")]
    private static partial Regex NomImage { get; }

    [GeneratedRegex("_F[0-9]+_")]
    private static partial Regex ImageDuFilm { get; }

    Reponse Enregistrer(Demande d)
    {
        Rendu r;
        try { r = Rendu.Lire(d.Corps); } catch (InvalidDataException) { throw new Refus(400, Tr("Notes illisibles.", "Unreadable notes.")); }
        lock (verrou)
        {
            var dossier = DossierOuvert(d);
            r.Fichier = medias[Arg(d, "id")];
            r.Change = Maintenant;
            // une note reprise que la personne vide elle-même ne revient pas toute seule
            if (r.Bilan is not { Vide: false } && medias[Arg(d, "id")] is var f && DossierDe(f, r.Taille).Rendu.Bilan is { Vide: false, De: not "" }) { apart[Path.GetFileName(f) + r.Taille] = true; GarderReglages(); }
            return Dit(Noter(dossier, r));
        }
    }

    static Reponse Dit(string texte) => Json(j => j.Cle("text").Texte(texte));

    /// Écrit les notes d'un rendu, et rend le texte que lira Claude.
    string Noter(string dossier, Rendu r, bool index = true)
    {
        var images = Path.Combine(dossier, "images");
        disque.CreerDossier(images);
        disque.Ecrire(Path.Combine(dossier, "notes.json"), r.Ecrire());
        // Les images d'une note supprimée partent avec elle ; le plan 1 d'un raccord en cours reste.
        var gardees = (r.Notes ?? []).Select(n => n.N).ToHashSet();
        if (r.Brouillon?.Raccord != null) gardees.Add(r.Suite);
        // Le détail d'une note dont le tracé a été effacé aussi.
        var sansTrace = (r.Notes ?? []).Where(n => !(n.Traces?.Count > 0)).Select(n => n.N).ToHashSet();
        var sansPlan1 = (r.Notes ?? []).Where(n => n.Raccord is { } c && !(c.Traces?.Count > 0)).Select(n => n.N).ToHashSet();
        foreach (var nom in Presentes(dossier).Where(n => NomImage.Match(n) is { Success: true } m && int.Parse(m.Groups[1].ValueSpan) is var i && (!gardees.Contains(i) || sansTrace.Contains(i) && n.EndsWith("_zoom.jpg", StringComparison.Ordinal) || sansPlan1.Contains(i) && n.EndsWith("_zoomavant.jpg", StringComparison.Ordinal))))
            try { disque.Effacer(Path.Combine(images, nom)); } catch (IOException) { }
        var texte = EcrireTexte(dossier, r);
        if (index) Indexer();
        return texte;
    }

    string EcrireTexte(string dossier, Rendu r)
    {
        var texte = r.Texte(dossier, Presentes(dossier));
        disque.Ecrire(Path.Combine(dossier, "NOTES.md"), Encoding.UTF8.GetBytes(texte));
        return texte;
    }

    void Indexer()
    {
        var s = new StringBuilder(Tr("# Rendus annotés, le plus récent en premier\n\nPour Claude : lire le NOTES.md du premier dossier, puis ouvrir ses images.\n\n", "# Annotated renders, most recent first\n\nFor Claude: read the NOTES.md of the first folder, then open its images.\n\n"));
        foreach (var (d, x) in Rendus(Notes).OrderByDescending(x => x.Rendu.Change, StringComparer.Ordinal))
            s.Append($"- {x.Change}{Tr(" :", ":")} {x.Notes?.Count ?? 0} note(s){(x.AUnBrouillon ? Tr(" et un brouillon", " and a draft") : "")}{(x.Parfaits is > 0 and var p ? Tr($", {p} passage(s) parfait(s)", $", {p} perfect section(s)") : "")}{(x.Globale() is { Length: > 0 } g ? ", " + g : "")}{(x.Decide is { Length: > 0 } c ? ", " + c : "")}{(x.Bilan is { De: not "", Vide: false } b ? Tr(", note copiée de ", ", rating copied from ") + b.De : "")}, {Path.GetFileName(d)}/NOTES.md, {Tr("fichier", "file")} {x.Fichier}{(x.Anciens is { Count: > 0 } a ? Tr(", avant : ", ", formerly: ") + string.Join(", ", a) : "")}\n");
        disque.Ecrire(Path.Combine(Notes, "INDEX.md"), Encoding.UTF8.GetBytes(s.ToString()));
    }

    Reponse Image(Demande d)
    {
        var nom = Arg(d, "name");
        if (!NomImage.IsMatch(nom)) throw new Refus(400, Tr("Nom d'image refusé.", "Image name refused."));
        if (d.Corps is not [0xFF, 0xD8, _, _, ..]) throw new Refus(400, Tr("Image illisible.", "Unreadable image."));
        lock (verrou)
        {
            var dossier = DossierOuvert(d);
            var r = Rendu.Lire(Contenu(Path.Combine(dossier, "notes.json")));
            disque.Ecrire(Path.Combine(dossier, "images", nom), d.Corps);
            // La note a changé d'image dans le film : celle d'avant s'en va, une fois la nouvelle écrite.
            if (Arg(d, "de") is { Length: > 0 } de && ImageDuFilm.Replace(nom, "_F" + de + "_", 1) is var ancienne && ancienne != nom && NomImage.IsMatch(ancienne) && disque.Voir(Path.Combine(dossier, "images", ancienne)) != null)
                try { disque.Effacer(Path.Combine(dossier, "images", ancienne)); } catch (IOException) { }
            return Dit(EcrireTexte(dossier, r));
        }
    }

    // ---------- donner une image ou un morceau de vidéo ----------

    Reponse ImageDeNote(string id, string nom)
    {
        string? dossier;
        lock (verrou) dossier = dossiers.GetValueOrDefault(id);
        if (dossier == null || !NomImage.IsMatch(nom)) throw new Refus(404, Tr("Image inconnue.", "Unknown image."));
        try { return new(200, "image/jpeg", Contenu(Path.Combine(dossier, "images", nom))); }
        catch (FileNotFoundException) { throw new Refus(404, Tr("Image pas encore là.", "Image not there yet.")); }
    }

    Reponse Media(Demande d, string id)
    {
        string? fichier;
        lock (verrou) fichier = medias.GetValueOrDefault(id);
        if (fichier == null) throw new Refus(404, Tr("Fichier inconnu.", "Unknown file."));
        Stream s;
        try { s = disque.Ouvrir(fichier); } catch (FileNotFoundException) { throw new Refus(404, Tr("Fichier introuvable.", "File not found.")); }
        using (s)
        {
            long taille = s.Length, de = 0, a = taille - 1;
            if (d.Plage is { } p && p.StartsWith("bytes=", StringComparison.Ordinal) && p[6..].Split('-') is [var x, var y])
            {
                if (x == "") de = Math.Max(0, taille - long.Parse(y, CultureInfo.InvariantCulture));
                else { de = long.Parse(x, CultureInfo.InvariantCulture); if (y != "") a = Math.Min(a, long.Parse(y, CultureInfo.InvariantCulture)); }
                if (de >= taille || a < de) return new(416, "text/plain", [], "bytes */" + taille);
                a = Math.Min(a, de + Morceau - 1);
            }
            else if (taille > 60 << 20) throw new Refus(413, Tr("Fichier trop gros pour être montré d'un bloc.", "File too large to be shown in one piece."));
            var b = new byte[a - de + 1];
            s.Position = de;
            s.ReadExactly(b);
            return new(d.Plage == null ? 200 : 206, Genres.Type(fichier), b, d.Plage == null ? null : $"bytes {de}-{a}/{taille}");
        }
    }
}
