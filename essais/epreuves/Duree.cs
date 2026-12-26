using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace Annoter.Essais;

/// Du vrai travail en boucle, et la mémoire relevée à la fin de chaque tour, toujours au même endroit : la liste, plus aucune note.
static partial class Program
{
    const string Lourde = "essai lourd.mp4";

    static void Duree(int minutes)
    {
        AssurerDossier();
        Remplir();
        Poser(Lourde);
        Liste("avec la vidéo lourde");
        var l = new List<Releve>();
        var csv = Path.Combine(preuves, "duree.csv");
        File.WriteAllText(csv, "minutes;app_mo;ecran_web_mo;poignees;programmes\n");
        app.Js("window.__tour=" + File.ReadAllText(Path.Combine(depot, "essais", "windows", "travail.js")));
        var chrono = Stopwatch.StartNew();
        for (int tour = 0; chrono.Elapsed.TotalMinutes < minutes; tour++)
        {
            app.Js("await __tour(" + JsonSerializer.Serialize(new[] { Lourde, Video, Autre }[tour % 3]) + ")", 240);
            var r = Relever(chrono.Elapsed.TotalMinutes);
            l.Add(r);
            var ligne = string.Create(CultureInfo.InvariantCulture, $"{r.Minutes:0.00};{r.App:0.0};{r.Web:0.0};{r.Poignees};{r.Programmes}");
            File.AppendAllText(csv, ligne + "\n");
            Console.WriteLine("  tour " + (tour + 1) + " : " + ligne);
        }
        Image("duree_fin");
        var restes = Directory.GetFiles(notes, "*.jpg", SearchOption.AllDirectories).Length;
        app.Ordre("ramasser");
        Fait(l.Count + " tours en " + (int)chrono.Elapsed.TotalMinutes + " min ; après un ramassage forcé, " + (int)Relever(0).Total + " Mo");
        var v = Tenue.Juger(l);
        foreach (var d in v.Faits) Fait(d);
        Vrai(Node("courbe.js", 60, csv, Path.Combine(preuves, "duree.png"), v.Chauffe.ToString(CultureInfo.InvariantCulture), v.Limite.ToString(CultureInfo.InvariantCulture)) == 0, "la courbe n'a pas pu être dessinée");
        images.Add("duree.png");
        Vrai(restes == 0, restes + " images de notes supprimées sont encore sur le disque");
        Vrai(v.Tenue, "la tenue dans la durée n'est pas prouvée, voir les faits");
    }

    static Releve Relever(double minutes)
    {
        double[] mo = [0, 0];
        int poignees = 0, n = 0;
        foreach (var p in app.Programmes())
            using (p)
                try { mo[p.Id == app.Pid ? 0 : 1] += p.PrivateMemorySize64 / 1e6; poignees += p.HandleCount; n++; } catch (InvalidOperationException) { } // il vient de se fermer
        return new(minutes, mo[0], mo[1], poignees, n);
    }
}
