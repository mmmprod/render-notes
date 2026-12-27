using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Windows.Storage;
using Annoter.Essais;

namespace Annoter;

/// Compilé seulement pour l'essai. Le programme d'épreuves, dehors, dépose un ordre dans le dossier privé de l'app ;
/// l'app l'exécute avec ses propres droits et répond à côté. Aucun port ouvert, l'enceinte n'est pas changée.
partial class Ecran
{
    partial void Essai() { Web.CoreWebView2.WebMessageReceived += (_, _) => Dater("liste"); _ = Obeir(); }

    /// Quand l'image de lancement est là, quand la liste l'est, en millisecondes depuis le départ du programme. Le fichier « sansimage » la retire, pour comparer.
    string temps = "";
    void Dater(string quoi) => temps += quoi + "=" + (int)(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds + ";";
    void Chronometrer()
    {
        if (File.Exists(Path.Combine(ApplicationData.Current.LocalFolder.Path, "sansimage"))) { Fond.Children.Remove(Lancement); return; }
        ((Windows.UI.Xaml.Media.ImageBrush)Lancement.Background).ImageOpened += (_, _) => Dater("image");
    }

    async Task Obeir()
    {
        var chargee = new TaskCompletionSource();
        Web.CoreWebView2.NavigationCompleted += (_, _) => chargee.TrySetResult();
        await chargee.Task;
        var d = Path.Combine(ApplicationData.Current.LocalFolder.Path, "essai");
        Directory.CreateDirectory(d);
        Battre(d);
        await File.WriteAllTextAsync(Path.Combine(d, "pret"), Environment.ProcessId.ToString());
        for (; ; await Task.Delay(40))
            foreach (var f in Directory.GetFiles(d, "ordre-*.txt").Order(StringComparer.Ordinal))
            {
                etape = "lit " + Path.GetFileName(f);
                var t = await Insister(() => File.ReadAllTextAsync(f));
                int i = t.IndexOf('\n');
                string dit;
                etape = "fait " + Path.GetFileName(f);
                try { dit = "ok\n" + await Faire(t[..i], t[(i + 1)..]); }
                catch (Exception e) { dit = "ko\n" + e; }
                etape = "répond à " + Path.GetFileName(f);
                await Insister(() => { File.Delete(f); return Task.FromResult(""); });
                var r = Path.Combine(d, "reponse" + Path.GetFileName(f)["ordre".Length..]);
                await Insister(async () => { await File.WriteAllTextAsync(r + ".tmp", dit); File.Move(r + ".tmp", r, true); return ""; });
                etape = "a fait " + Path.GetFileName(f) + (reprises == 0 ? "" : ", " + reprises + " reprises");
            }
    }

    int reprises;

    /// Un antivirus peut tenir un fichier tout neuf : sans reprise, l'app d'essai se tairait pour toujours.
    async Task<string> Insister(Func<Task<string>> f)
    {
        for (int i = 0; ; i++)
            try { return await f(); }
            catch (Exception e) when (i < 50 && e is IOException or UnauthorizedAccessException) { reprises++; await Task.Delay(40); }
    }

    async Task<string> Faire(string quoi, string corps)
    {
        var l = corps.Split('\n');
        return quoi switch
        {
            "js" => await Js(corps),
            "dossier" => Dire(await Sondes.Dossier(l[0], l[1])),
            "internet" => Dire(await Sondes.Internet(l[0], l[1])),
            "envoyer" => await Envoyer(l[0]),
            "aller" => await Aller(l[0]),
            "disque" => Disque(l[0]),
            "bac" => await Task.Run(() => Bac(l[0])),
            "repos" => Repos(l[0]),
            "temps" => temps + "couverte=" + (Fond.Children.Count - 1),
            "ramasser" => await Web.CoreWebView2.CallDevToolsProtocolMethodAsync("HeapProfiler.collectGarbage", "{}"),
            _ => throw new ArgumentException("ordre inconnu : " + quoi)
        };
    }

    bool sansRepos;

    /// « non » : l'app réduite se comporte comme avant la 2.9, pour comparer. Rend le nombre de fois où son moteur a été mis en pause.
    string Repos(string dit) { if (dit != "") sansRepos = dit == "non"; return pauses.ToString(); }

    volatile string etape = "";

    /// Deux battements, l'un depuis l'écran, l'autre à côté : si l'app se tait, on sait ce qui est arrêté et où elle en était.
    void Battre(string d)
    {
        var t = new Windows.UI.Xaml.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        t.Tick += (_, _) => Noter("ecran");
        t.Start();
        battement = new(_ => Noter("fond"), null, 0, 1000);
        void Noter(string f) { try { File.WriteAllText(Path.Combine(d, f + ".vie"), DateTime.Now.ToString("HH:mm:ss") + " " + etape + ", travaux en attente " + ThreadPool.PendingWorkItemCount + ", fils " + ThreadPool.ThreadCount + ", page " + Volatile.Read(ref demandes)); } catch (IOException) { } }
    }
    System.Threading.Timer? battement;

    static string Bac(string fichier)
    {
        var d = new DisqueWindows();
        var l = new List<string> { "place : " + (d.PlaceCorbeille(fichier) >> 20) + " Mo" };
        try { d.Jeter(fichier); l.Add("jeté sans erreur"); } catch (Exception e) { l.Add("jeté : " + e.Message); }
        return string.Join('\n', l);
    }

    static string Dire(List<Sondes.Tentative> l) => string.Join('\n', l.Select(x => x.Etat + "\t" + x.Geste + "\t" + x.Reponse));

    /// Exécute un morceau de programme dans la page, attend sa promesse et rend sa valeur en JSON.
    async Task<string> Js(string corps)
    {
        var c = Web.CoreWebView2;
        await c.ExecuteScriptAsync("window.__essai=null;(async()=>{" + corps + "\n})().then(v=>__essai={v:v===undefined?null:v},e=>__essai={e:String(e&&e.stack||e)})");
        for (; ; await Task.Delay(30))
        {
            var r = await c.ExecuteScriptAsync("window.__essai===undefined?{e:'la page a été remplacée'}:window.__essai");
            if (r == "null") continue;
            if (r.StartsWith("{\"e\"")) throw new Exception(r);
            return r["{\"v\":".Length..^1];
        }
    }

    /// Envoie un texte depuis la page. Rend « passe » ou « rate », la consigne de la page qui l'a arrêté, ou l'erreur du réseau.
    Task<string> Envoyer(string adresse) => Reseau(adresse, async () =>
    {
        var r = await Js("let consigne='';const f=e=>consigne=e.effectiveDirective;document.addEventListener('securitypolicyviolation',f)\n"
            + "const r=await fetch('" + adresse + "',{method:'POST',mode:'no-cors',body:'essai'}).then(()=>'passe',()=>'rate')\n"
            + "await new Promise(f=>setTimeout(f,300));document.removeEventListener('securitypolicyviolation',f);return r+' '+consigne");
        return r.Trim('"').Replace(' ', '\t');
    });

    /// Quitte la page de l'app pour une autre adresse, comme le ferait un lien piégé. Rend « passe » ou « rate », rien, l'erreur du réseau.
    Task<string> Aller(string adresse) => Reseau(adresse, async () =>
    {
        var fini = new TaskCompletionSource<string>();
        libre = true;
        void Arrive(CoreWebView2 s, CoreWebView2NavigationCompletedEventArgs e) => fini.TrySetResult((e.IsSuccess ? "passe" : "rate") + "\t");
        Web.CoreWebView2.NavigationCompleted += Arrive;
        try { Web.CoreWebView2.Navigate(adresse); return await fini.Task; }
        finally { Web.CoreWebView2.NavigationCompleted -= Arrive; libre = false; }
    });

    /// Tente, et lit dans le journal de l'écran web pourquoi la demande vers cette adresse a échoué.
    async Task<string> Reseau(string adresse, Func<Task<string>> tenter)
    {
        var c = Web.CoreWebView2;
        string? demande = null, erreur = null;
        void Part(CoreWebView2 _, CoreWebView2DevToolsProtocolEventReceivedEventArgs e)
        {
            using var j = JsonDocument.Parse(e.ParameterObjectAsJson);
            if (j.RootElement.GetProperty("request").GetProperty("url").GetString() == adresse) demande = j.RootElement.GetProperty("requestId").GetString();
        }
        void Rate(CoreWebView2 _, CoreWebView2DevToolsProtocolEventReceivedEventArgs e)
        {
            using var j = JsonDocument.Parse(e.ParameterObjectAsJson);
            if (j.RootElement.GetProperty("requestId").GetString() == demande) erreur = j.RootElement.GetProperty("errorText").GetString();
        }
        var parties = c.GetDevToolsProtocolEventReceiver("Network.requestWillBeSent");
        var ratees = c.GetDevToolsProtocolEventReceiver("Network.loadingFailed");
        parties.DevToolsProtocolEventReceived += Part;
        ratees.DevToolsProtocolEventReceived += Rate;
        try
        {
            await c.CallDevToolsProtocolMethodAsync("Network.enable", "{}");
            var r = await tenter();
            for (int i = 0; i < 40 && demande != null && erreur == null && r.StartsWith("rate"); i++) await Task.Delay(50);
            return r + "\t" + erreur;
        }
        finally
        {
            await c.CallDevToolsProtocolMethodAsync("Network.disable", "{}");
            parties.DevToolsProtocolEventReceived -= Part;
            ratees.DevToolsProtocolEventReceived -= Rate;
        }
    }

    /// Tout ce que l'app sait faire sur le disque, dans un dossier donné par la personne.
    static string Disque(string dossier)
    {
        var d = new DisqueWindows();
        var l = new List<string>();
        void Pas(string geste, Func<string> f)
        {
            try { l.Add("passe\t" + geste + "\t" + f()); } catch (Exception e) { l.Add("raté\t" + geste + "\t" + e.GetType().Name + " : " + e.Message.ReplaceLineEndings(" ")); }
        }
        string sous = Path.Combine(dossier, "essai_disque", "images"), f = Path.Combine(sous, "é a.txt");
        string Lu() { using var s = new StreamReader(d.Ouvrir(f)); return s.ReadToEnd(); }
        Pas("lister", () => string.Join(", ", d.Lister(dossier).Select(e => e.Nom + (e.Dossier ? "/" : " " + e.Taille))));
        Pas("créer un dossier dans un dossier", () => { d.CreerDossier(sous); return d.Voir(sous)?.Dossier == true ? "là" : throw new IOException("absent"); });
        Pas("écrire un fichier neuf", () => { d.Ecrire(f, "un"u8.ToArray()); return Lu() == "un" ? "relu" : throw new IOException("lu : " + Lu()); });
        Pas("remplacer d'un bloc", () => { d.Ecrire(f, "deux, plus long"u8.ToArray()); return Lu() == "deux, plus long" && d.Lister(sous).Count == 1 ? "relu, rien d'autre" : throw new IOException("lu : " + Lu() + ", " + d.Lister(sous).Count + " fichiers"); });
        Pas("voir la taille et la date", () => { var e = d.Voir(f)!.Value; return e.Taille == 15 && (DateTime.UtcNow - e.Modifie).Duration() < TimeSpan.FromMinutes(2) ? "justes" : throw new IOException(e.ToString()); });
        Pas("effacer l'image d'une note supprimée", () => { d.Effacer(f); return d.Voir(f) == null ? "parti" : throw new IOException("encore là"); });
        // un autre programme lit le fichier pendant une seconde, comme le fait un antivirus
        string Tenu(string g, Action geste)
        {
            var t = d.Creer(g);
            var lache = Task.Run(async () => { await Task.Delay(1000); t.Dispose(); });
            try { geste(); return "attendu, puis fait"; } finally { lache.Wait(); }
        }
        string neuf = Path.Combine(sous, "neuf.tmp"), range = Path.Combine(sous, "rangé.mp4");
        Pas("ranger une copie qu'un autre programme lit", () => { var r = Tenu(neuf, () => d.Deplacer(neuf, range)); return d.Voir(range) != null && d.Voir(neuf) == null ? r : throw new IOException("mal rangée"); });
        Pas("effacer un fichier qu'un autre programme lit", () => { var r = Tenu(neuf, () => d.Effacer(neuf)); d.Effacer(range); return d.Voir(neuf) == null ? r : throw new IOException("encore là"); });
        return string.Join('\n', l);
    }

    /// Une page servie par l'app sans sa consigne « rien d'extérieur » : seul Windows peut alors empêcher un envoi.
    static bool PageOuverte(string chemin, out byte[] page)
    {
        page = Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><title>Essai sans consigne</title><body style='background:#3a3a3a;color:#f1f1f1;font:24px Segoe UI'>Page d'essai, sans consigne de sécurité.");
        return chemin == "/essai/ouverte";
    }
}
