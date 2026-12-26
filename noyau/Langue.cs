namespace Annoter;

/// La langue de l'app : l'anglais, sauf si la personne choisit le français dans les Réglages.
public static class Langue
{
    public static bool Francais;
    public static string Tr(string fr, string en) => Francais ? fr : en;
}
