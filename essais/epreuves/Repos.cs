using System.Diagnostics;

namespace Annoter.Essais;

/// Réduite, l'app rend ses vidéos, ses images et met son moteur en pause ; recouverte par une autre fenêtre, elle n'en fait rien ;
/// rouverte, elle reprend exactement où elle était.
static partial class Program
{
    const string Etat = "return JSON.stringify({i:cur?ici():-1,shown,busy,want,z,px,py,texte:$('texte').value,doc:cur&&cur.doc,haut:$('accueil').scrollTop,cartes:document.querySelectorAll('.carte').length})";

    static void Repos()
    {
        AssurerDossier();
        Remplir();
        for (int i = 0; i < 23; i++)
        {
            Allonger(Lourde, $"lourde {i:00}.mp4", i);
            Allonger(Fixe, $"image {i:00}.png", i);
        }
        app.Js("vus='';await lister()");
        Prete();

        var liste = Comparer("liste de 24 vidéos et 24 images");
        Recouverte();
        app.Cliquer(Carte(Video) + ".querySelector('.carte')");
        Ouverte(Video);
        app.Js("aller(437);await pose();z=2;cadrer();$('texte').focus();$('texte').value='pas fini, au milieu d\\'une ph';$('texte').dispatchEvent(new Event('input',{bubbles:true}));await new Promise(f=>setTimeout(f,900));await flush();document.activeElement.blur()");
        app.Jusque("!usine||Object.keys(reserve).length>=pts.length", 90, "la réserve d'images ne se remplit pas");
        var video = Comparer("vidéo ouverte");
        AllersRetours();
        Vrai(liste.reduite < liste.visible * .6 && video.reduite < video.visible, "réduite, l'app ne rend pas assez de mémoire");
        app.Cliquer("$('retour')");
        app.Jusque("!$('accueil').hidden&&document.querySelector('.carte')", 20, "l'app n'est pas revenue à la liste");
    }

    /// Une copie que l'app prend pour un autre fichier : quelques octets de plus à la fin.
    static void Allonger(string de, string vers, int i)
    {
        var f = Path.Combine(rendus, vers);
        File.Copy(Path.Combine(depot, "essais", "videos", de), f, true);
        using var s = new FileStream(f, FileMode.Append);
        s.Write(new byte[8 + i]);
    }

    /// Toutes les vignettes à l'écran sont dessinées, ou la vidéo ouverte est à son image.
    static void Prete() => app.Jusque("!dort&&!busy&&want==null&&[...document.querySelectorAll('#recents video[src]')].every(v=>v.readyState>=2||!v.offsetParent)", 60, "l'écran n'est pas prêt");

    static (double visible, double reduite) Comparer(string quoi)
    {
        var l = app.Programmes().Select(p => p.Id).ToArray();
        var roles = l.ToDictionary(id => id, Machine.Role);
        (double mo, double processeur, string detail) Mesurer()
        {
            double Temps() => l.Sum(id => { try { return Process.GetProcessById(id).TotalProcessorTime.TotalSeconds; } catch (ArgumentException) { return 0; } });
            var t = Temps();
            var c = Stopwatch.StartNew();
            Thread.Sleep(8000);
            var m = Machine.Memoires(l);
            return (m.Values.Sum(), (Temps() - t) / c.Elapsed.TotalSeconds * 100, string.Join(", ", m.Where(x => x.Value > 5).Select(x => roles[x.Key] + " " + x.Value.ToString("0"))));
        }
        app.Ordre("repos", "non");
        Thread.Sleep(5000);
        var visible = Mesurer();
        app.Reduire();
        Thread.Sleep(12000);
        var avant = Mesurer();
        app.Rouvrir();
        Prete();
        int n = int.Parse(app.Ordre("repos", "oui"));
        app.Reduire();
        Thread.Sleep(12000);
        var apres = Mesurer();
        app.Rouvrir();
        Prete();
        int pauses = int.Parse(app.Ordre("repos")) - n;
        Fait($"{quoi} : à l'écran {visible.mo:0} Mo et {visible.processeur:0.0} % d'un cœur ; réduite comme avant {avant.mo:0} Mo et {avant.processeur:0.0} % ; réduite maintenant {apres.mo:0} Mo et {apres.processeur:0.0} % ; moteur mis en pause {pauses} fois");
        Fait("à l'écran : " + visible.detail);
        Fait("réduite comme avant : " + avant.detail);
        Fait("réduite maintenant : " + apres.detail);
        Vrai(pauses == 1, "le moteur n'a pas été mis en pause");
        return (visible.mo, apres.mo);
    }

    /// Une fenêtre plein écran par-dessus : l'app reste éveillée.
    static void Recouverte()
    {
        int n = int.Parse(app.Ordre("repos"));
        using var p = Process.Start(new ProcessStartInfo("notepad.exe") { UseShellExecute = true });
        nint f = 0;
        Appli.Attendre(() => (f = Machine.DevantNous()) != 0 && !app.EstDevant(f), 20, "la fenêtre qui recouvre ne s'est pas ouverte");
        Machine.PleinEcran(f);
        Thread.Sleep(10000);
        var dit = app.Textes("return [String(!!dort),String(veut),String(document.querySelectorAll('#recents video[src]').length)]");
        Fait("recouverte dix secondes par une fenêtre plein écran : endormie " + dit[0] + ", repos demandé " + dit[1] + ", vidéos de la liste encore chargées " + dit[2]);
        Machine.Fermer(f);
        Vrai(dit[0] == "false" && dit[1] == "false" && dit[2] != "0" && app.Ordre("repos") == n.ToString(), "recouverte, l'app s'est endormie");
        app.Devant();
    }

    static void AllersRetours()
    {
        Machine.Garer();
        app.Devant();
        Prete();
        int n = int.Parse(app.Ordre("repos"));
        string e0 = app.Js(Etat), a = Path.Combine(preuves, "repos_avant.png"), b = Path.Combine(preuves, "repos_apres.png");
        Thread.Sleep(1000);
        Images.Capturer(a);
        double pire = 0;
        for (int i = 1; i <= 20; i++)
        {
            app.Reduire();
            Thread.Sleep(i % 4 == 0 ? 9000 : i % 4 == 1 ? 300 : 2500); // tantôt aussitôt rouverte, tantôt après que Windows a suspendu l'app
            var c = Stopwatch.StartNew();
            app.Rouvrir();
            Prete();
            pire = Math.Max(pire, c.Elapsed.TotalSeconds);
            var e = app.Js(Etat);
            Vrai(e == e0, "au tour " + i + ", l'app n'est plus au même endroit : " + e0 + " puis " + e);
            Machine.Garer();
            Thread.Sleep(700);
            Images.Capturer(b);
            var (oui, dit) = Images.Pareil(a, b, 60); // sans la barre des tâches, dont l'horloge tourne
            if (!oui)
            {
                Thread.Sleep(3000);
                Images.Capturer(b);
                var (enfin, encore) = Images.Pareil(a, b, 60);
                Fait("tour " + i + " : " + dit + " ; trois secondes après, " + encore);
                oui = enfin;
            }
            Vrai(oui, "au tour " + i + ", l'écran n'est plus le même : " + dit);
        }
        Fait($"vingt allers-retours : même image, même zoom, même note en cours, même écran ; moteur mis en pause {int.Parse(app.Ordre("repos")) - n} fois ; prête au pire en {pire:0.0} s, ordre d'essai compris");
    }
}
