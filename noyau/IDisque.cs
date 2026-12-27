namespace Annoter;

public readonly record struct Entree(string Nom, bool Dossier, long Taille, DateTime Modifie);

/// Ce que l'app fait sur le disque, et rien d'autre. Dans l'app, chaque appel passe par les fonctions
/// que Windows réserve aux apps enfermées ; dans les essais d'ici, par les fonctions ordinaires.
public interface IDisque
{
    /// Le contenu d'un dossier, par ordre de nom ; vide s'il n'est pas lisible.
    List<Entree> Lister(string dossier);
    /// Rien si le fichier n'existe pas ou n'a pas été donné à l'app.
    Entree? Voir(string chemin);
    /// Un fichier absent se signale par FileNotFoundException, tout autre ennui par IOException.
    Stream Ouvrir(string fichier);
    /// Écrit d'un bloc : jamais de fichier à moitié écrit à la place de l'ancien.
    void Ecrire(string fichier, byte[] contenu);
    /// Un fichier neuf, à remplir petit à petit : la copie d'une vidéo.
    Stream Creer(string fichier);
    void CreerDossier(string dossier);
    /// Change la place ou le nom d'un fichier ou d'un dossier entier ; rien ne doit déjà être à l'arrivée. IOException si c'est un autre disque.
    void Deplacer(string de, string vers);
    /// Pour de bon : ce que l'app a fait elle-même (l'image d'une note supprimée, une copie ratée), et ce que la personne efface après l'avertissement.
    void Effacer(string fichier);
    /// Seulement un dossier déjà vide.
    void EffacerDossier(string dossier);
    /// La taille, en octets, que la Corbeille du disque de ce fichier peut garder ; 0 si elle ne garde rien. Au-delà, Windows efface pour de bon, sans le dire.
    long PlaceCorbeille(string fichier);
    /// Vers la Corbeille, jamais un effacement définitif.
    void Jeter(string fichier);
}

/// Un fichier donné dans une fenêtre de Windows ou glissé sur l'app. S'il est hors des dossiers donnés, `Ouvrir` est la seule façon de le lire.
public sealed record Choisi(string Chemin, long Taille, Func<Stream> Ouvrir);

/// Ce que l'app demande à Windows de montrer.
public interface IFenetres
{
    /// La fenêtre qui donne un dossier à l'app ; rien si la personne la referme.
    string? Dossier();
    /// La fenêtre qui donne un seul fichier ; rien si la personne la referme.
    Choisi? Fichier();
    /// Le dernier fichier glissé sur l'app.
    Choisi? Depose();
    /// Rend à Windows les dossiers dont l'app n'a plus besoin.
    void Garder(IReadOnlyList<string> dossiers);
    /// Ouvre un dossier dans l'Explorateur, ces fichiers-là sélectionnés.
    void Montrer(string dossier, IReadOnlyList<string> fichiers);
    void MontrerCorbeille();
}
