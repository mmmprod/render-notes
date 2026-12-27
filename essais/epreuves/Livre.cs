namespace Annoter.Essais;

/// Le paquet à donner, sans aucun code d'essai : l'app n'obéit à rien ni ne répond, tout se fait à la souris et se lit à l'écran.
static partial class Program
{
    const string Nom = "Render Notes 2.9.4";

    static int Livre(string famille, string ou, string dossier)
    {
        (depot, preuves) = (Path.GetFullPath(ou), Directory.CreateDirectory(dossier).FullName);
        Console.WriteLine("Écran 1920 x 1080 : " + Machine.Agrandir(1920, 1080));
        Remplir();
        try
        {
            Ouvrir("1_premier_lancement");
            var b = Images.Bouton() ?? throw new Exception("le bouton « Choisir mon dossier » n'est pas à l'écran");
            Fait($"« Choisir mon dossier » vu en {b.x}, {b.y}");
            Machine.Cliquer(b.x, b.y);
            Selecteur.Choisir(rendus, () => Image("2_choix_du_dossier"));
            var v = Vignette("le dossier choisi ne montre pas ses vidéos");
            Image("3_dossier_montre");
            Machine.Cliquer(v.x + 40, v.y + 40);
            Appli.Attendre(() => Images.NumeroALEcran() != null, 30, "le rendu ne s'ouvre pas");
            var numero = Images.NumeroALEcran();
            Fait("un rendu s'ouvre, l'image " + numero + " est à l'écran, entière");
            Image("4_rendu_ouvert");
            var f = Machine.Fenetre(Nom);
            var l = Machine.EcranWeb(famille).Append(System.Diagnostics.Process.GetProcessesByName("AnnoterRendus")[0].Id).ToArray();
            double avant = Machine.Memoire(l);
            Machine.Reduire(f);
            Thread.Sleep(15000);
            double apres = Machine.Memoire(l);
            Machine.PleinEcran(f);
            Appli.Attendre(() => Images.NumeroALEcran() == numero, 15, "réduite puis rouverte, elle ne montre pas la même image");
            Fait($"réduite quinze secondes : {avant:0} Mo à l'écran, {apres:0} Mo réduite ; rouverte, l'image {numero} est de nouveau à l'écran");
            Machine.Fermer(f);
            Appli.Attendre(() => Machine.Fenetre(Nom) == 0, 15, "l'app ne se ferme pas");
            Thread.Sleep(4000);
            Ouvrir("5_rouverte");
            Appli.Attendre(() => Images.NumeroALEcran() == numero, 30, "l'app n'est pas revenue au rendu ouvert, ou à une autre image");
            Fait("rouverte, elle retrouve son dossier sans le redemander, et revient au même rendu, à la même image");
        }
        catch (Exception e) { Console.WriteLine("RATÉE\n" + e); Image("echec"); return 1; }
        Console.WriteLine("TENUE   le paquet à donner");
        return 0;

        void Ouvrir(string image)
        {
            Machine.ReduireTout();
            Fait("l'app est " + Machine.Lancer(famille));
            Appli.Attendre(() => Machine.Fenetre(Nom) != 0, 60, "pas de fenêtre « " + Nom + " »");
            Machine.PleinEcran(Machine.Fenetre(Nom));
            Thread.Sleep(8000);
            Image(image);
        }

        (int x, int y) Vignette(string sinon)
        {
            (int x, int y)? v = null;
            Appli.Attendre(() => (v = Images.Repere()) != null, 30, sinon);
            Thread.Sleep(1500);
            return v!.Value;
        }
    }
}
