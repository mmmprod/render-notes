using System.Diagnostics;
using System.Text.Json;

namespace Annoter.Essais;

/// Les mêmes gestes, joués dans l'app puis dans la 1.5 : les deux dossiers de notes doivent être les mêmes.
static partial class Program
{
    static void NotesIdentiques()
    {
        AssurerDossier();
        var noms = new { video = Video, autre = Autre, fixe = Fixe };
        var scenario = Path.Combine(depot, "essais", "scenario.js");

        Remplir();
        Liste("remis à neuf");
        var chrono = Stopwatch.StartNew();
        var vuApp = app.Textes("return await (" + File.ReadAllText(scenario) + "\n)(" + JsonSerializer.Serialize(noms, Lisible) + ")", 300);
        Fait("gestes joués dans l'app en " + (int)chrono.Elapsed.TotalSeconds + " s, page de " + app.Page.largeur + " x " + app.Page.hauteur + " à l'échelle " + app.Page.echelle);
        Image("notes_app");
        var notesApp = Garder("notes_app");
        app.Fermer();

        // Même chemin de dossier, vidé, et même taille de page : les notes portent le chemin de la vidéo et la place des tracés.
        var (reglages, sortie) = (Path.Combine(preuves, "temoin.json"), Path.Combine(preuves, "ecran_1.5.json"));
        int Modele(bool corrige)
        {
            Remplir();
            File.WriteAllText(reglages, JsonSerializer.Serialize(new { programme = temoin, rendus, scenario, noms, app.Page.largeur, app.Page.hauteur, app.Page.echelle, sortie, capture = Path.Combine(preuves, corrige ? "notes_1.5.png" : "notes_1.5_telle_quelle.png"), corrige }));
            chrono.Restart();
            return Node("temoin.js", 180, reglages);
        }
        // La 1.5 se fige parfois quand un raccord commencé dans une vidéo se finit dans une autre qui a un brouillon.
        // C'est son défaut, pas celui de l'app : on le dit, puis on rejoue avec sa page corrigée de ces trois mots.
        int code = Modele(false);
        if (code == 3) { Fait("la 1.5 telle quelle s'est figée sur son défaut connu ; rejouée avec cette seule ligne de sa page corrigée"); images.Add("notes_1.5_telle_quelle.png"); code = Modele(true); }
        else File.Move(Path.Combine(preuves, "notes_1.5_telle_quelle.png"), Path.Combine(preuves, "notes_1.5.png"), true);
        Vrai(code == 0, "temoin.js s'est arrêté avec le code " + code);
        Fait("mêmes gestes joués dans la 1.5 en " + (int)chrono.Elapsed.TotalSeconds + " s");
        images.Add("notes_1.5.png");
        var vuTemoin = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(sortie))!;
        var notesTemoin = Garder("notes_1.5");
        app.Lancer();

        int visibles = 0;
        var bilan = Comparaison.Comparer(notesTemoin, notesApp, (a, b) => { var (invisible, dit) = Images.Ecart(a, b); if (!invisible) visibles++; return dit; });
        Fait(bilan.Identiques + " fichiers identiques à l'octet près (dates d'écriture mises à part)");
        foreach (var x in bilan.Images) Fait("image dont les octets diffèrent : " + x);
        foreach (var x in bilan.Ecarts) Fait("écart : " + x);
        var ecran = vuTemoin.Zip(vuApp).Where(x => x.First != x.Second).Select(x => "à l'écran, la 1.5 dit « " + x.First + " », l'app « " + x.Second + " »").ToList();
        foreach (var x in ecran) Fait(x);
        Fait(vuApp.Count + " constats à l'écran dans l'app, " + vuTemoin.Count + " dans la 1.5, " + ecran.Count + " différents");
        var faux = Numeros(notesApp);

        Vrai(bilan.Identiques > 0 && bilan.Ecarts.Count == 0 && visibles == 0, "les notes ne sont pas les mêmes");
        Vrai(vuApp.Count == vuTemoin.Count && ecran.Count == 0, "l'écran ne dit pas la même chose");
        Vrai(faux == 0, faux + " images de notes ne sont pas l'image annoncée");
    }

    /// Chaque image enregistrée sans tracé porte son numéro : il doit être celui de son nom de fichier.
    static int Numeros(string dossier)
    {
        int faux = 0, bons = 0;
        foreach (var f in Directory.GetFiles(dossier, "N*.jpg", SearchOption.AllDirectories).Where(f => f.EndsWith("_brut.jpg") || f.EndsWith("_avant.jpg")))
        {
            int attendu = f.Contains(Path.GetFileNameWithoutExtension(Fixe)) ? 1234 : int.Parse(Path.GetFileName(f)[5..9]);
            var lu = Images.NumeroDe(f);
            if (lu == attendu) { bons++; continue; }
            faux++;
            Fait(Path.GetRelativePath(dossier, f) + " porte " + (lu?.ToString() ?? "un numéro illisible") + " au lieu de " + attendu);
        }
        Fait(bons + " images de notes portent le bon numéro, " + faux + " un autre");
        return bons == 0 ? 1 : faux;
    }

    static string Garder(string nom)
    {
        var d = Path.Combine(preuves, nom);
        foreach (var f in Directory.GetFiles(notes, "*", SearchOption.AllDirectories))
        {
            var g = Path.Combine(d, Path.GetRelativePath(notes, f));
            Directory.CreateDirectory(Path.GetDirectoryName(g)!);
            File.Copy(f, g, true);
        }
        return d;
    }

    /// Lance un des petits programmes de essais/windows, et montre ce qu'il dit.
    static int Node(string script, int secondes, params string[] arguments)
    {
        using var p = Process.Start(new ProcessStartInfo("node", [Path.Combine(depot, "essais", "windows", script), .. arguments]))!;
        if (!p.WaitForExit(secondes * 1000)) { p.Kill(true); throw new TimeoutException(script + " n'a pas fini en " + secondes + " s"); }
        return p.ExitCode;
    }
}
