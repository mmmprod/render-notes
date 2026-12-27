using static Annoter.Langue;

namespace Annoter;

/// Clic droit sur une vignette : la note du rendu entier se copie, puis se colle sur un autre rendu. Étoiles, choix, style et raison ;
/// jamais les notes posées sur une image, qui ne valent que pour leur vidéo.
public sealed partial class Noyau
{
    Bilan? copiee; // telle qu'elle était au moment de copier : la suite du modèle n'y change rien

    /// Le rendu d'un fichier de la liste, avec le dossier de ses notes. À appeler sous le verrou.
    (string Dossier, Rendu Rendu) DeLaListe(string id)
    {
        if (medias.GetValueOrDefault(id) is not { } fichier || disque.Voir(fichier) is not { Dossier: false } vu) throw new Refus(404, Tr("Fichier introuvable.", "File not found."));
        return DossierDe(fichier, vu.Taille);
    }

    Reponse Copier(Demande d)
    {
        var id = Lu.Lire(d.Corps, o => o.Texte("id"));
        lock (verrou)
        {
            var r = DeLaListe(id).Rendu;
            if (r.Bilan is not { Vide: false } b) throw new Refus(409, Tr("Ce rendu n'a pas encore de note globale. Les notes posées sur une image ne se copient pas : elles ne valent que pour leur vidéo.", "This render has no overall rating yet. Notes placed on a frame are not copied: they only make sense on their own video."));
            copiee = b.Copie(b.De == "" ? Path.GetFileName(r.Fichier) : b.De);
            return Json(j => { j.Cle("rating").Texte(r.Bref); j.Cle("notes").Entier(r.Notes?.Count ?? 0); });
        }
    }

    /// Un rendu déjà noté ne change pas tant que la personne n'a pas dit oui : la réponse montre les deux notes.
    Reponse Coller(Demande d)
    {
        var (id, oui) = Lu.Lire(d.Corps, o => (o.Texte("id"), o.Si("replace", v => v.GetBoolean())));
        lock (verrou)
        {
            if (copiee == null) throw new Refus(409, Tr("Rien à coller : copie d'abord une note.", "Nothing to paste: copy a rating first."));
            var (dossier, r) = DeLaListe(id);
            if (!oui && r.Bilan is { Vide: false } b) return Json(j => { j.Cle("rated").Texte(r.Bref); j.Cle("why").Texte(b.Raison.Trim()); });
            r.Bilan = copiee.Copie(copiee.De);
            r.Change = Maintenant;
            Noter(dossier, r);
            return Json(j => j.Cle("pasted").Oui(true));
        }
    }
}
