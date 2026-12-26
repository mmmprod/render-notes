using System.Diagnostics;
using System.Text.Json;

namespace Annoter.Essais;

/// L'app enfermée, vue de dehors : la lancer, cliquer dedans, lui donner un ordre, la fermer.
sealed class Appli(string famille, string titre)
{
    readonly string prive = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", famille, "LocalState", "essai");
    /// Le dossier privé où l'app garde ses réglages.
    public string Dossier => Path.GetDirectoryName(prive)!;
    int suite;
    (int x, int y, double k) place;
    public int Pid { get; private set; }
    /// La page de l'app, en points : la 1.5 est ensuite ouverte à la même taille.
    public (int largeur, int hauteur, double echelle) Page { get; private set; }
    nint Fenetre => Machine.Fenetre(titre);

    public void Reduire() { Machine.Reduire(Fenetre); Appli.Attendre(() => Machine.Reduite(Fenetre), 5, "la fenêtre ne se réduit pas"); }
    public bool EstDevant(nint f) => f == Fenetre;
    public void Rouvrir() => Machine.Rouvrir(Fenetre);
    public void Devant() { Machine.PleinEcran(Fenetre); Thread.Sleep(1200); }

    /// Rend ce qu'il a fallu faire pour la lancer.
    public string Lancer()
    {
        if (Directory.Exists(prive)) foreach (var f in Directory.GetFiles(prive)) File.Delete(f);
        Machine.ReduireTout();
        var dit = Machine.Lancer(famille);
        var pret = Path.Combine(prive, "pret");
        // l'app peut être encore en train de l'écrire
        Attendre(() => { try { return int.TryParse(File.ReadAllText(pret), out var n) && (Pid = n) > 0; } catch (IOException) { return false; } }, 60, "l'app n'a pas affiché son écran en 60 s (" + dit + ")");
        Attendre(() => Fenetre != 0, 10, "pas de fenêtre d'app");
        Machine.PleinEcran(Fenetre);
        Jusque("typeof vus==='string'&&vus", 30, "la page de l'app n'a pas montré sa liste");
        Thread.Sleep(800);
        Reperer();
        return dit;
    }

    /// Cherche sur la capture d'écran où la page est dessinée, à l'aide de deux coins magenta posés un instant.
    void Reperer()
    {
        var t = Nombres("const d=document.createElement('div');d.id='__coins';d.style='position:fixed;inset:0;z-index:2147483647;pointer-events:none;background:linear-gradient(#f0f,#f0f) 0 0/40px 40px no-repeat,linear-gradient(#f0f,#f0f) 100% 100%/40px 40px no-repeat';document.body.append(d);" + Peint + "return [innerWidth,innerHeight,devicePixelRatio]");
        (int, int, double)? vue = null;
        Attendre(() =>
        {
            vue = Images.Page(t[0], t[1]);
            return vue != null;
        }, 10, "la page de l'app n'est pas entière à l'écran");
        Js("document.getElementById('__coins').remove();" + Peint);
        place = vue!.Value;
        Page = ((int)t[0], (int)t[1], t[2]);
    }

    /// Laisse à la page le temps de se redessiner.
    public const string Peint = "await new Promise(f=>requestAnimationFrame(()=>requestAnimationFrame(f)));";

    /// Un vrai clic de souris, là où l'élément est dessiné à l'écran. L'élément est donné par une expression de la page.
    public void Cliquer(string element, bool droit = false)
    {
        var p = Nombres("const e=" + element + ";if(!e)throw new Error('absent');e.scrollIntoView({block:'nearest'});" + Peint
            + "const r=e.getBoundingClientRect(),x=r.left+r.width/2,y=r.top+r.height/2,t=document.elementFromPoint(x,y);"
            + "if(!t||!e.contains(t))throw new Error('caché par '+(t&&(t.id||t.className||t.tagName)));return [x,y]");
        Machine.Cliquer((int)Math.Round(place.x + p[0] * place.k), (int)Math.Round(place.y + p[1] * place.k), droit);
    }

    public string Ordre(string quoi, string corps = "", int secondes = 45)
    {
        var id = (++suite).ToString("D5");
        var f = Path.Combine(prive, "ordre-" + id + ".txt");
        File.WriteAllText(f + ".tmp", quoi + "\n" + corps);
        File.Move(f + ".tmp", f);
        var r = Path.Combine(prive, "reponse-" + id + ".txt");
        try { Attendre(() => File.Exists(r), secondes, ""); }
        catch (TimeoutException) { throw new TimeoutException("l'app n'a pas répondu à « " + quoi + " » en " + secondes + " s ; ordre " + id + (File.Exists(f) ? " encore là" : " effacé") + ", il est " + DateTime.Now.ToString("HH:mm:ss") + " ; " + Vie("ecran") + " ; " + Vie("fond")); }
        var t = File.ReadAllText(r);
        File.Delete(r);
        return t.StartsWith("ok\n") ? t[3..] : throw new Exception("l'app répond : " + t[3..]);
    }

    public string Vie(string qui) { try { return qui + " : " + File.ReadAllText(Path.Combine(prive, qui + ".vie")); } catch (IOException e) { return qui + " : " + e.Message; } }

    /// Exécute un morceau de programme dans la page et rend sa valeur en JSON.
    public string Js(string corps, int secondes = 45) => Ordre("js", corps, secondes);
    double[] Nombres(string corps) => JsonSerializer.Deserialize<double[]>(Js(corps))!;
    public List<string> Textes(string corps, int secondes = 45) => JsonSerializer.Deserialize<List<string>>(Js(corps, secondes))!;

    /// Attend qu'une condition soit vraie dans la page.
    public void Jusque(string condition, int secondes, string sinon)
    {
        if (Js("for(const fin=performance.now()+" + secondes * 1000 + ";!(" + condition + ");){if(performance.now()>fin)return false;await new Promise(f=>setTimeout(f,30))}return true", secondes + 15) != "true") throw new TimeoutException(sinon);
    }

    /// L'app et les programmes de son écran web.
    public List<Process> Programmes()
    {
        var l = new List<Process> { Process.GetProcessById(Pid) };
        foreach (var id in Machine.EcranWeb(famille))
            try { l.Add(Process.GetProcessById(id)); } catch (ArgumentException) { }
        return l;
    }

    /// Après une épreuve ratée : l'app peut être coincée dans une fenêtre ou un ordre, on repart de zéro.
    public void Relancer()
    {
        try { var p = Process.GetProcessById(Pid); p.Kill(); p.WaitForExit(5000); } catch (ArgumentException) { }
        Thread.Sleep(1500);
        Lancer();
    }

    public void Fermer()
    {
        var p = Process.GetProcessById(Pid);
        Machine.Fermer(Fenetre);
        if (!p.WaitForExit(15000)) { p.Kill(); throw new Exception("l'app ne s'est pas fermée en 15 s"); }
        Thread.Sleep(1500);
    }

    public static void Attendre(Func<bool> f, int secondes, string sinon)
    {
        for (var fin = DateTime.Now.AddSeconds(secondes); ; Thread.Sleep(50))
        {
            if (f()) return;
            if (DateTime.Now > fin) throw new TimeoutException(sinon);
        }
    }
}
