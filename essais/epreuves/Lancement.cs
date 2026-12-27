using System.Drawing;

namespace Annoter.Essais;

/// L'image de lancement : là avant la liste, partie après, et l'app ne s'ouvre pas plus tard qu'en s'en passant.
static partial class Program
{
    static void Lancement()
    {
        AssurerDossier();
        Remplir();
        app.Js("if($('accueil').hidden) $('retour').click()");
        app.Jusque("!$('accueil').hidden&&!liste&&document.querySelector('.carte')", 20, "la liste ne revient pas");
        var temoin = Path.Combine(app.Dossier, "sansimage");
        List<int> avec = [], sans = [], image = [];
        try
        {
            app.Fermer(); app.Lancer(); // le premier lancement paie ce que les autres trouvent prêt
            for (int i = 0; i < 16; i++) // un sur deux sans l'image : la même app, la même machine, au même moment
            {
                if (i % 2 == 0) File.WriteAllText(temoin, ""); else File.Delete(temoin);
                app.Fermer();
                app.Lancer();
                var t = app.Ordre("temps").Split(';').Select(x => x.Split('=')).ToDictionary(x => x[0], x => int.Parse(x[1]));
                Vrai(t["couverte"] == 0, "l'image cache encore la page");
                Vrai(t.ContainsKey("image") == (i % 2 == 1), i % 2 == 1 ? "l'image de lancement ne s'est pas chargée" : "le témoin a l'image : rien à comparer");
                (i % 2 == 0 ? sans : avec).Add(t["liste"]);
                if (i % 2 == 1) image.Add(t["image"]);
            }
        }
        finally { File.Delete(temoin); }
        Fait("du départ à la liste, en ms, avec l'image : " + string.Join(" ", avec) + " ; sans : " + string.Join(" ", sans));
        Fait($"au milieu : {Milieu(avec)} avec, {Milieu(sans)} sans ; l'image est là à {Milieu(image)}");
        Vrai(Milieu(image) < Milieu(avec), "l'image arrive après la liste");
        Vrai(Milieu(avec) - Milieu(sans) < 200, "l'image retarde l'ouverture");
        app.Fermer();
        Planche();
    }

    static int Milieu(List<int> l) => l.Order().ElementAt(l.Count / 2);

    /// Le lancement vu à l'écran, toutes les 100 ms, en une planche écrite aussi dans le journal : c'est le seul endroit d'où elle se relit partout.
    static void Planche()
    {
        List<Bitmap> vues = [];
        bool fini = false;
        var t = Task.Run(() => { while (!fini && vues.Count < 40) { using var b = Images.Ecran(); vues.Add(new Bitmap(b, 384, 216)); Thread.Sleep(100); } });
        app.Lancer();
        fini = true;
        t.Wait();
        using var p = new Bitmap(384 * 5, 216 * ((vues.Count + 4) / 5));
        using (var g = Graphics.FromImage(p)) for (int i = 0; i < vues.Count; i++) g.DrawImage(vues[i], i % 5 * 384, i / 5 * 216, 384, 216);
        p.Save(Path.Combine(preuves, "lancement.jpg"), System.Drawing.Imaging.ImageFormat.Jpeg);
        foreach (var x in Convert.ToBase64String(File.ReadAllBytes(Path.Combine(preuves, "lancement.jpg"))).Chunk(4000)) Console.WriteLine("PLANCHE " + new string(x));
    }
}
