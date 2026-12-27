using System.Text.RegularExpressions;
using static Annoter.Langue;

namespace Annoter;

/// Depuis une prise cochée : ouvrir son dossier dans l'Explorateur, ou lui donner un nom qui parle. Ses notes la suivent.
public sealed partial class Noyau
{
    [GeneratedRegex(@"\A(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³])(\..*)?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NomReserve { get; }

    /// Une fenêtre par dossier, les prises cochées sélectionnées dedans.
    Reponse OuvrirDossiers(Demande d)
    {
        var ids = Lu.Lire(d.Corps, o => o.Liste("ids", v => v.GetString() ?? "")) ?? [];
        List<string> l;
        lock (verrou) l = [.. ids.Select(i => medias.GetValueOrDefault(i)).OfType<string>()];
        l = l.FindAll(p => disque.Voir(p) != null);
        if (l.Count == 0) throw new Refus(404, Tr("Fichier introuvable.", "File not found."));
        foreach (var g in l.GroupBy(p => Path.GetDirectoryName(p)!).Take(5)) fenetres.Montrer(g.Key, [.. g]); // au-delà, l'écran serait couvert de fenêtres
        return Fait(() => { });
    }

    /// Le nom que Windows acceptera, avec l'extension du fichier.
    static string NomPermis(string voulu, string extension)
    {
        var nom = voulu.Trim();
        if (nom.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) nom = nom[..^extension.Length];
        nom = nom.TrimEnd('.', ' ');
        if (nom == "") throw new Refus(400, Tr("Écris un nom.", "Type a name."));
        if (nom.Any(c => c < ' ' || "<>:\"/\\|?*".Contains(c))) throw new Refus(400, Tr("Windows refuse ces signes dans un nom : ", "Windows does not allow these signs in a name: ") + "< > : \" / \\ | ? *");
        if (NomReserve.IsMatch(nom)) throw new Refus(400, Tr("Windows garde ce nom pour lui. Choisis-en un autre.", "Windows keeps this name for itself. Pick another one."));
        return nom + extension;
    }

    /// Renomme le fichier, l'original avec la copie rangée par l'app, et emmène ses notes : son dossier, son NOTES.md, et les raccords des autres rendus
    /// qui le citent. L'ancien nom reste écrit dans ses notes, même s'il n'en avait pas encore. Si une étape échoue, tout revient comme avant.
    Reponse Renommer(Demande d)
    {
        var q = Lu.Lire(d.Corps, o => (Id: o.Texte("id"), Nom: o.Texte("name")));
        string? fichier;
        lock (verrou) fichier = medias.GetValueOrDefault(q.Id);
        if (fichier == null || disque.Voir(fichier) is not { Dossier: false } vu) throw new Refus(404, Tr("Fichier introuvable.", "File not found."));
        string avant = Path.GetFileName(fichier), nom = NomPermis(q.Nom, Path.GetExtension(fichier)), nouveau;
        if (nom == avant) return Json(j => j.Cle("id").Texte(q.Id));

        bool rangee;
        lock (verrou) rangee = Dans(Notes, fichier);
        var places = (rangee ? Copies(fichier, vu.Taille, ToutVoir(out _)) : [fichier]).ToDictionary(p => p, p => Path.Combine(Path.GetDirectoryName(p)!, nom));
        if (places.Values.Any(p => p.Length > 250)) throw new Refus(400, Tr("Ce nom est trop long pour Windows.", "This name is too long for Windows."));
        var pris = new Refus(409, Tr("Ce nom est déjà pris. Choisis-en un autre.", "This name is already taken. Pick another one."));
        if (!nom.Equals(avant, StringComparison.OrdinalIgnoreCase) && places.Values.Any(p => disque.Voir(p) != null)) throw pris;

        lock (verrou)
        {
            // un fichier se reconnaît à son nom et à sa taille : deux rendus ne peuvent pas partager les deux
            if (Rendus(Notes).Any(x => x.Rendu.Taille == vu.Taille && Path.GetFileName(x.Rendu.Fichier) == nom)) throw pris;
            var (de, r) = DossierDe(fichier, vu.Taille);
            bool neuf = disque.Voir(de) == null;
            var vers = Places(nom).First(p => p.Equals(de, StringComparison.OrdinalIgnoreCase) || disque.Voir(p) == null);
            var defaire = new Stack<Action>();
            void Deplacer(string a, string b) { disque.Deplacer(a, b); defaire.Push(() => disque.Deplacer(b, a)); }
            void Garder(string f) { var b = Contenu(f); defaire.Push(() => disque.Ecrire(f, b)); }
            void Reecrire(string dossier, Rendu x)
            {
                foreach (var f in new[] { "notes.json", "NOTES.md" }) if (disque.Voir(Path.Combine(dossier, f)) != null) Garder(Path.Combine(dossier, f));
                Noter(dossier, x, false);
            }
            try
            {
                foreach (var (a, b) in places) Deplacer(a, b);
                if (neuf) defaire.Push(() => { if (disque.Voir(vers) != null) EffacerCopie(vers); });
                else if (vers != de) Deplacer(de, vers);
                foreach (var (a, b) in places.ToList()) if (Path.GetDirectoryName(a) == de) places[a] = Path.Combine(vers, nom);
                r.Fichier = nouveau = places[fichier];
                r.Anciens = [.. (r.Anciens ?? []).Append(avant).Where(a => a != nom).Distinct()];
                if (neuf) r.Change = vu.Modifie.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture); // renommer n'est pas annoter : l'index garde ses dernières notes en tête
                Reecrire(vers, r);
                foreach (var (dossier, x) in Rendus(Notes).ToList())
                {
                    var cites = (x.Notes ?? []).Append(x.Brouillon).Select(n => n?.Raccord).OfType<Raccord>().Where(c => places.ContainsKey(c.Fichier)).ToList();
                    foreach (var c in cites) c.Fichier = places[c.Fichier];
                    if (cites.Count > 0) Reecrire(dossier, x);
                }
                Indexer();
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                bool revenu = true;
                while (defaire.TryPop(out var f)) try { f(); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { revenu = false; }
                throw new Refus(500, (revenu ? Tr("Pas renommé, rien n'a changé : ", "Not renamed, nothing has changed: ") : Tr("Le changement de nom s'est arrêté en route : ", "Renaming stopped halfway: ")) + e.Message);
            }
            foreach (var id in dossiers.Where(x => x.Value == de).Select(x => x.Key).ToList()) dossiers[id] = vers;
            if (places.TryGetValue(dernier.Fichier, out var suite)) dernier.Fichier = suite;
            vus[nom + vu.Taille] = true;
            if (apart.ContainsKey(avant + vu.Taille)) apart[nom + vu.Taille] = true;
            try { GarderReglages(); } catch (IOException) { } // rien de perdu : ses notes la disent déjà vue
            return Json(j => j.Cle("id").Texte(Inscrire(nouveau)));
        }
    }
}
