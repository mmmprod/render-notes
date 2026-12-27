using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using static Annoter.Langue;

namespace Annoter;

sealed class Trace // trace, point ou fleche ; positions de 0 à 1 dans l'image
{
    public string T = "";
    public List<(double X, double Y)>? Pts;
}

sealed class Raccord // le plan 1 ; le plan 2 est l'image de la note
{
    public string Fichier = ""; // si le plan 1 vient d'un autre rendu
    public int Image, L, H;
    public double Instant;
    public List<Trace>? Traces;
    public List<string>? Soucis;
}

sealed class Note
{
    public int N, Image; // 0 = première image
    public int? Fin;
    public double Instant, InstantFin;
    public List<Trace>? Traces;
    public string Texte = "", Avis = ""; // avis sur un passage, du In au Out : parfait, pas bon, ou rien
    public Raccord? Raccord;
}

sealed class Bilan // le rendu entier
{
    public SortedDictionary<string, int>? Etoiles; // critère -> 1 à 5
    public int? Sur10; // versions 1.1 et 1.2
    public string Style = "", Raison = "", Decision = ""; // décision : garde, refuse, refait, ou rien
    public string De = ""; // la note vient d'un autre rendu, celui-ci ; rien dès que la personne la retouche
    public bool Suit; // reprise toute seule d'une même prise : elle suit ce que devient l'autre

    public bool Vide => !(Etoiles?.Count > 0) && Sur10 == null && Style == "" && Raison.Trim() == "" && Decision == "";
    public Bilan Copie(string de) => new() { Etoiles = Etoiles == null ? null : new(Etoiles, StringComparer.Ordinal), Sur10 = Sur10, Style = Style, Raison = Raison, Decision = Decision, De = de };
    public bool Pareil(Bilan b) => Sur10 == b.Sur10 && Style == b.Style && Raison == b.Raison && Decision == b.Decision && De == b.De && Suit == b.Suit && (Etoiles ?? []).SequenceEqual(b.Etoiles ?? []);
}

/// Les notes d'un rendu : notes.json, et le texte NOTES.md que lit Claude. En français, les deux sont ceux de la 1.5, à l'octet près. notes.json est le même dans les deux langues.
sealed class Rendu
{
    public string Fichier = "", Genre = "", Change = ""; // genre : video ou image
    public long Taille;
    public int L, H, Images, Suite;
    public double Cadence, Duree;
    public List<string>? Anciens; // les noms d'avant, si la personne a renommé le fichier : Claude retrouve le rendu par eux
    public List<Note>? Notes;
    public Note? Brouillon;
    public Bilan? Bilan;

    // Les mêmes critères, dans le même ordre, sont dans ecran/index.html.
    static readonly (string Cle, string Nom, string Anglais)[] criteres = [("prompt", "Fidèle à ma demande", "Matches my request"), ("lumiere", "Lumière", "Lighting"), ("qualite", "Qualité graphique", "Visual quality"), ("decor", "Rendu du décor", "Environment rendering"), ("objets", "Fidélité objets et décor", "Props and set accuracy"), ("scene", "Mise en scène", "Directing"),
        ("jeu", "Jeu d'acteur", "Acting"), ("comedien", "Fidélité du comédien", "Actor likeness"), ("coherence", "Cohérence et logique", "Consistency and logic"), ("physique", "Physique", "Physics")];

    // Ce que la page range en français dans notes.json : l'avis, ce qui cloche dans un raccord, le style.
    static readonly Dictionary<string, string> anglais = new()
    {
        ["parfait"] = "perfect", ["pas bon"] = "not good",
        ["Il manque"] = "Missing", ["En trop"] = "Extra", ["Regard"] = "Eyeline", ["Geste"] = "Action", ["Entrée ou sortie"] = "Entrance or exit", ["Costume"] = "Wardrobe", ["Accessoire"] = "Prop",
        ["Décor"] = "Set", ["Lumière"] = "Lighting", ["Visage"] = "Face", ["Faux raccord dans l'axe"] = "Bad cut on axis", ["Saut d'axe"] = "Crossed the line",
        ["Animé, 3D peinte"] = "Animated, painted 3D", ["Animé, 3D lisse"] = "Animated, smooth 3D", ["Animé, dessin 2D"] = "Animated, 2D drawing", ["Prise de vue réelle"] = "Live action", ["Autre"] = "Other"
    };
    static string Dit(string mot) => Tr(mot, anglais.GetValueOrDefault(mot, mot));

    // ---------- notes.json ----------

    public static Rendu Lire(byte[] json) => Lu.Lire(json, o => new Rendu
    {
        Fichier = o.Texte("file"), Anciens = o.Liste("names", v => v.GetString() ?? ""), Taille = o.Si("size", v => v.GetInt64()), Genre = o.Texte("kind"), L = o.Entier("w"), H = o.Entier("h"),
        Cadence = o.Reel("fps"), Images = o.Entier("frames"), Duree = o.Reel("duration"), Suite = o.Entier("next"),
        Notes = o.Liste("notes", UneNote), Brouillon = o.Si("draft", UneNote), Change = o.Texte("updated"),
        Bilan = o.Si("grade", g => new Bilan
        {
            Etoiles = g.Si("stars", e => new SortedDictionary<string, int>(e.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32()), StringComparer.Ordinal)),
            Sur10 = g.Si("score", v => (int?)v.GetInt32()), Style = g.Texte("style"), Raison = g.Texte("why"),
            Decision = g.Texte("decision") is "garde" or "refuse" or "refait" ? g.Texte("decision") : "", De = g.Texte("from"), Suit = g.Texte("from") != "" && g.Si("follows", v => v.GetBoolean())
        })
    });

    static Note UneNote(JsonElement o) => new()
    {
        N = o.Entier("n"), Image = o.Entier("frame"), Fin = o.Si("end", v => (int?)v.GetInt32()), Instant = o.Reel("time"), InstantFin = o.Reel("endTime"),
        Traces = o.Liste("marks", UneTrace), Texte = o.Texte("text"), Avis = o.Texte("verdict") is "parfait" or "pas bon" ? o.Texte("verdict") : "",
        Raccord = o.Si("cut", c => new Raccord
        {
            Fichier = c.Texte("file"), Image = c.Entier("frame"), Instant = c.Reel("time"), L = c.Entier("w"), H = c.Entier("h"),
            Traces = c.Liste("marks", UneTrace), Soucis = c.Liste("kinds", k => k.GetString() ?? "")
        })
    };

    static Trace UneTrace(JsonElement o) => new() { T = o.Texte("t"), Pts = o.Liste("pts", p => (p[0].GetDouble(), p[1].GetDouble())) };

    public byte[] Ecrire(bool aere = true)
    {
        var j = new Json(aere);
        void Traces(List<Trace>? l) => j.Cle("marks").Liste(l, t => j.Objet(() => { j.Cle("t").Texte(t.T); j.Cle("pts").Liste(t.Pts, p => j.Liste([p.X, p.Y], x => j.Reel(x))); }));
        void Une(Note n) => j.Objet(() =>
        {
            j.Cle("n").Entier(n.N); j.Cle("frame").Entier(n.Image); j.Cle("end"); if (n.Fin is { } f) j.Entier(f); else j.Nul();
            j.Cle("time").Reel(n.Instant); j.Cle("endTime").Reel(n.InstantFin); Traces(n.Traces); j.Cle("text").Texte(n.Texte);
            if (n.Avis != "") j.Cle("verdict").Texte(n.Avis);
            if (n.Raccord is not { } c) return;
            j.Cle("cut").Objet(() =>
            {
                if (c.Fichier != "") j.Cle("file").Texte(c.Fichier);
                j.Cle("frame").Entier(c.Image); j.Cle("time").Reel(c.Instant); j.Cle("w").Entier(c.L); j.Cle("h").Entier(c.H); Traces(c.Traces);
                j.Cle("kinds").Liste(c.Soucis, k => j.Texte(k));
            });
        });
        return j.Objet(() =>
        {
            j.Cle("file").Texte(Fichier); if (Anciens is { Count: > 0 }) j.Cle("names").Liste(Anciens, a => j.Texte(a)); j.Cle("size").Entier(Taille); j.Cle("kind").Texte(Genre); j.Cle("w").Entier(L); j.Cle("h").Entier(H);
            j.Cle("fps").Reel(Cadence); j.Cle("frames").Entier(Images); j.Cle("duration").Reel(Duree); j.Cle("next").Entier(Suite);
            j.Cle("notes").Liste(Notes, Une); j.Cle("draft"); if (Brouillon is { } b) Une(b); else j.Nul();
            if (Bilan is { } g) j.Cle("grade").Objet(() =>
            {
                if (g.Decision != "") j.Cle("decision").Texte(g.Decision);
                if (g.Etoiles is { Count: > 0 } e) j.Cle("stars").Objet(() => { foreach (var (k, v) in e) j.Cle(k).Entier(v); });
                if (g.Sur10 is { } n) j.Cle("score").Entier(n);
                j.Cle("style").Texte(g.Style); j.Cle("why").Texte(g.Raison);
                if (g.De != "") j.Cle("from").Texte(g.De);
                if (g.Suit) j.Cle("follows").Oui(true);
            });
            j.Cle("updated").Texte(Change);
        }).Octets();
    }

    // ---------- NOTES.md ----------

    public bool AUnBrouillon => Brouillon is { } b && (b.Texte.Trim() != "" || b.Traces?.Count > 0 || b.Raccord is { } c && (c.Traces?.Count ?? 0) + (c.Soucis?.Count ?? 0) > 0);

    /// La personne s'en est occupée : des notes, un brouillon ou un avis sur le rendu entier.
    public bool Traite => Notes?.Count > 0 || AUnBrouillon || Bilan != null;

    public int Parfaits => Notes?.Count(n => n.Avis == "parfait") ?? 0;

    int Etoile(string critere) => Bilan?.Etoiles?.GetValueOrDefault(critere) is int v and >= 1 and <= 5 ? v : 0;

    /// Ce que la personne a décidé du rendu entier, pour Claude ; vide si rien.
    public string Decide => Bilan?.Decision switch { "garde" => Tr("on garde", "keep"), "refuse" => Tr("on ne garde pas", "do not keep"), "refait" => Tr("on refait", "redo"), _ => "" };

    /// Le choix et la moyenne, comme sur la vignette.
    public string Bref => string.Join(" ", new[] { Bilan?.Decision switch { "garde" => Tr("Gardé", "Kept"), "refuse" => Tr("Pas gardé", "Not kept"), "refait" => Tr("À refaire", "Redo"), _ => "" },
        Moyenne is { } m ? "★ " + Json.Nombre(Math.Round(m * 10, MidpointRounding.AwayFromZero) / 10).Replace('.', Francais ? ',' : '.') : "" }.Where(t => t != ""));

    public IEnumerable<(string Critere, int Note)> Etoiles => criteres.Select(c => (c.Cle, Etoile(c.Cle))).Where(e => e.Item2 > 0);

    /// La moyenne des critères notés, sur 5 ; rien si aucun ne l'est. Une note des versions 1.1 et 1.2, sur 10, est ramenée sur 5.
    public double? Moyenne => criteres.Select(c => Etoile(c.Cle)).Where(v => v > 0).ToList() is { Count: > 0 } l ? (double)l.Sum() / l.Count : Bilan?.Sur10 / 2.0;

    /// La note du rendu entier, en toutes lettres ; vide si aucun critère n'est noté.
    public string Globale()
    {
        if (!criteres.Any(c => Etoile(c.Cle) > 0)) return Bilan?.Sur10 is { } n ? n + Tr(" sur 10", " out of 10") : "";
        double m = Moyenne!.Value;
        string Virgule(double x) => Json.Nombre(Math.Round(x * 10, MidpointRounding.AwayFromZero) / 10).Replace('.', Francais ? ',' : '.'); // même arrondi que dans la page
        return Virgule(m) + Tr(m < 2 ? " étoile" : " étoiles", m == 1 ? " star" : " stars") + Tr(" sur 5 (", " out of 5 (") + Virgule(2 * m) + Tr(" sur 10)", " out of 10)");
    }

    static string F(double x, int decimales) => x.ToString("F" + decimales, CultureInfo.InvariantCulture);

    static string Heure(double t)
    {
        long ms = (long)(t * 1000 + .5);
        return $"{ms / 60000:D2}:{ms / 1000 % 60:D2}.{ms % 1000:D3}";
    }

    /// `presentes` : les images de notes qui sont sur le disque.
    public string Texte(string dossier, HashSet<string> presentes)
    {
        var s = new StringBuilder();
        s.Append(Tr($"# Notes sur {Path.GetFileName(Fichier)}\n\n- Fichier : {Fichier}\n", $"# Notes on {Path.GetFileName(Fichier)}\n\n- File: {Fichier}\n"));
        foreach (var a in Anciens ?? []) s.Append(Tr("- Ancien nom : ", "- Former name: ") + a + "\n");
        bool video = Genre == "video";
        if (L == 0) s.Append(Tr("- Chargé, pas encore lu par l'app\n", "- Loaded, not read by the app yet\n"));
        else if (video) s.Append(Tr($"- {L} x {H}, {F(Cadence, 3)} images par seconde, {Images} images, {Heure(Duree)}\n- L'image 1 est la première du fichier (dans ffmpeg, n = numéro moins 1).\n",
            $"- {L} x {H}, {F(Cadence, 3)} frames per second, {Images} frames, {Heure(Duree)}\n- Frame 1 is the first of the file (in ffmpeg, n = number minus 1).\n"));
        else s.Append(Tr($"- Image fixe, {L} x {H}\n", $"- Still image, {L} x {H}\n"));
        s.Append(Tr($"- Positions depuis le coin haut gauche. Dernier changement : {Change}\n- Dossier : {dossier}\n", $"- Positions from the top left corner. Last change: {Change}\n- Folder: {dossier}\n"));
        s.Append(TexteBilan());
        string annotee = Tr("Image annotée", "Annotated image"), net = Tr("Détail net", "Clean detail"), nue = Tr("Image sans tracé", "Image without marks"), un = Tr(", plan 1", ", shot 1"), deux = Tr(", plan 2", ", shot 2"), points = Tr(" :", ":");
        foreach (var n in (Notes ?? []).OrderBy(n => n.Image))
        {
            s.Append($"\n## Note {n.N}");
            if (video) s.Append(Tr($" : image {n.Image + 1}, ", $": frame {n.Image + 1}, ") + Heure(n.Instant));
            if (video && n.Fin is { } fin) s.Append(Tr($", jusqu'à l'image {fin + 1}, ", $", to frame {fin + 1}, ") + Heure(n.InstantFin));
            if (n.Avis != "") s.Append(Tr(", passage " + n.Avis, ", " + Dit(n.Avis) + " section"));
            s.Append(Corps(n));
            (string Cle, string Quoi, string Plus)[] images = n.Raccord == null ? [("note", annotee, ""), ("zoom", net, ""), ("brut", nue, "")]
                : [("raccord", annotee, Tr(", les deux plans côte à côte, plan 1 à gauche", ", the two shots side by side, shot 1 on the left")), ("zoomavant", net, un), ("zoom", net, deux),
                    ("avant", nue, un), ("brut", nue, deux)];
            foreach (var (cle, quoi, plus) in images)
            {
                var nom = $"N{n.N:D2}_F{(cle.EndsWith("avant") ? n.Raccord!.Image : n.Image) + 1:D4}_{cle}.jpg";
                if (presentes.Contains(nom)) s.Append($"- {quoi}{points} images/{nom}{plus}\n");
            }
            if (n.Raccord is { Fichier: not "" } r) s.Append($"- {Tr("Fichier du plan 1 :", "File of shot 1:")} {r.Fichier}\n");
        }
        if (AUnBrouillon)
        {
            s.Append(Tr("\n## Brouillon pas encore ajouté", "\n## Draft not added yet"));
            if (video) s.Append(Tr($" : image {Brouillon!.Image + 1}, ", $": frame {Brouillon!.Image + 1}, ") + Heure(Brouillon.Instant));
            s.Append(Corps(Brouillon!));
        }
        return s.ToString();
    }

    string TexteBilan()
    {
        if (Bilan is not { } g) return "";
        string note = Globale(), raison = g.Raison.Trim();
        if (note == "" && raison == "" && Decide == "") return "";
        bool notes = criteres.Any(c => Etoile(c.Cle) > 0);
        var etoiles = new StringBuilder(g.De == "" ? "" : Tr($"- Note copiée de {g.De} : la personne a donné la même aux deux, ce n'est pas un second jugement.\n", $"- Rating copied from {g.De}: the person gave both the same one, it is not a second opinion.\n"));
        if (Decide != "") etoiles.Append(Tr("- Décision : ", "- Decision: ") + Decide + "\n");
        if (!notes && etoiles.Length > 0) etoiles.Append('\n');
        if (notes)
        {
            foreach (var (cle, nom, en) in criteres) etoiles.Append(Tr("- " + nom + " : ", "- " + en + ": ") + (Etoile(cle) is > 0 and var v ? v + Tr(" sur 5\n", " out of 5\n") : "n/a\n"));
            etoiles.Append(Tr("- La note du rendu entier est la moyenne des critères notés, calculée par l'app.\n- n/a : pas noté, ne compte pas dans la moyenne. Ce n'est pas un défaut : ce plan ne permet pas toujours d'en juger.\n\n",
                "- The rating of the whole render is the average of the rated criteria, worked out by the app.\n- n/a: not rated, not counted in the average. It is not a fault: this shot does not always allow judging it.\n\n"));
        }
        return $"\n## {Tr("Le rendu entier :", "The whole render:")} {(note == "" ? Tr("pas encore de note", "not rated yet") : note)}, {Tr("style :", "style:")} {(g.Style == "" ? Tr("pas dit", "not given") : Dit(g.Style))}\n\n{etoiles}{(raison == "" ? Tr("(raison pas dite)", "(no reason given)") : raison)}\n";
    }

    /// Le texte d'une note, puis ses tracés.
    string Corps(Note n)
    {
        var texte = n.Texte.Trim();
        if (n.Raccord is not { } c) return $"\n\n{(texte != "" ? texte : n.Avis == "parfait" ? Tr("(à garder tel quel)", "(keep as is)") : n.Avis != "" ? Tr("(sans précision)", "(no details)") : Tr("(pas encore de texte)", "(no text yet)"))}\n\n{Reperes(n.Traces, L, H, 1, "")}";
        var s = $"\n\n{Tr("Raccord entre le plan 1", "Continuity between shot 1")} ({Ou(c.Fichier == "" ? Genre : Genres.De(c.Fichier), c.Image, c.Instant, c.Fichier)}) {Tr("et le plan 2", "and shot 2")} ({Ou(Genre, n.Image, n.Instant, c.Fichier == "" ? "" : Fichier)}).\n";
        if (c.Soucis?.Count > 0) s += Tr("Ce qui cloche, coché : ", "What's off, ticked: ") + Regex.Replace(string.Join(", ", c.Soucis.Select(Dit)), @"\s+", " ").Trim() + ".\n";
        if (texte != "") s += "\n" + texte + "\n";
        return s + "\n" + Reperes(c.Traces, c.L, c.H, 1, Tr("plan 1, ", "shot 1, ")) + Reperes(n.Traces, L, H, (c.Traces?.Count ?? 0) + 1, Tr("plan 2, ", "shot 2, "));
    }

    /// Où se trouve un plan : son image et son instant, et son fichier s'il vient d'ailleurs.
    static string Ou(string genre, int image, double instant, string fichier) => string.Join(", ",
        ((string?[])[genre == "video" ? Tr("image ", "frame ") + $"{image + 1}, {Heure(instant)}" : null, fichier != "" ? Tr("fichier ", "file ") + Path.GetFileName(fichier) : null]).Where(x => x != null));

    /// Les tracés d'une note, en pourcentages et en pixels.
    static string Reperes(List<Trace>? traces, int l, int h, int premier, string plan)
    {
        var s = new StringBuilder();
        string pc = Tr(" %", "%"), a = Tr("à", "to");
        for (int i = 0; i < (traces?.Count ?? 0); i++)
        {
            if (traces![i] is not { Pts: { Count: > 0 } p } t) continue;
            string Point((double X, double Y) q) => $"x {F(q.X * 100, 1)}{pc}, y {F(q.Y * 100, 1)}{pc} (pixel {(int)(q.X * l)}, {(int)(q.Y * h)})";
            s.Append($"- {Tr("Repère", "Mark")} {i + premier}, {plan}");
            if (t.T == "point") s.Append($"{Tr("point :", "point:")} {Point(p[0])}\n");
            else if (t.T == "fleche") s.Append(Tr($"flèche : de {Point(p[0])} vers {Point(p[^1])}\n", $"arrow: from {Point(p[0])} to {Point(p[^1])}\n"));
            else
            {
                double x0 = Math.Min(1, p.Min(q => q.X)), y0 = Math.Min(1, p.Min(q => q.Y)), x1 = Math.Max(0, p.Max(q => q.X)), y1 = Math.Max(0, p.Max(q => q.Y));
                s.Append($"{Tr("zone tracée :", "drawn area:")} x {F(x0 * 100, 1)} {a} {F(x1 * 100, 1)}{pc}, y {F(y0 * 100, 1)} {a} {F(y1 * 100, 1)}{pc} (pixels {(int)(x0 * l)},{(int)(y0 * h)} {a} {(int)(x1 * l)},{(int)(y1 * h)})\n");
            }
        }
        return s.ToString();
    }
}

/// Ce que l'app sait annoter.
public static class Genres
{
    static readonly Dictionary<string, (string Genre, string Type)> connus = new(StringComparer.OrdinalIgnoreCase)
    {
        [".mp4"] = ("video", "video/mp4"), [".mov"] = ("video", "video/mp4"), [".m4v"] = ("video", "video/mp4"), [".webm"] = ("video", "video/webm"), [".mkv"] = ("video", "video/webm"),
        [".png"] = ("image", "image/png"), [".jpg"] = ("image", "image/jpeg"), [".jpeg"] = ("image", "image/jpeg"), [".webp"] = ("image", "image/webp")
    };

    public static IReadOnlyCollection<string> Extensions => connus.Keys;
    public static string De(string fichier) => connus.TryGetValue(Path.GetExtension(fichier), out var g) ? g.Genre : "";
    public static string Type(string fichier) => connus[Path.GetExtension(fichier)].Type;
}
