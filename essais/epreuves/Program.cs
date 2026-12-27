using System.Security.Cryptography;
using System.Text.Json;

namespace Annoter.Essais;

/// Les épreuves de l'app enfermée. Usage : Epreuves <famille du paquet> <dépôt> <programme 1.5> <dossier des preuves> [épreuve]...
/// Sans liste, les neuf premières. « duree=30 » (minutes) et « temoin » (l'app installée avec la permission Internet) se demandent.
/// Chaque refus est d'abord tenté par ce programme ordinaire, où il doit passer : sinon il ne prouverait rien.
static partial class Program
{
    static readonly List<string> faits = [], images = [];
    static string depot = "", temoin = "", preuves = "";
    static Appli app = null!;

    const string Site = "http://www.msftconnecttest.com/connecttest.txt", Page = "https://annoter.example/";
    const string Video = "essai une minute.mp4", Autre = "essai deux, été.mp4", Fixe = "essai image.png";
    const string PetiteImage = "iVBORw0KGgoAAAANSUhEUgAAACAAAAASCAIAAAC1qksFAAAAH0lEQVR42mNwa9pCU8QwasGoBaMWjFowasGoBfSwAABpH1cu++09ywAAAABJRU5ErkJggg=="; // un petit PNG bleu
    static readonly string bureau = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    static readonly string pdf = Path.Combine(bureau, "PDF d'essai.pdf");
    static readonly string rendus = Environment.GetEnvironmentVariable("ESSAI_RENDUS") ?? @"C:\Essai annoter\Rendus", notes = Path.Combine(rendus, "NOTES_RENDUS");
    static readonly DateTime hier = DateTime.Today.AddHours(-9);
    static readonly JsonSerializerOptions Lisible = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [STAThread]
    static int Main(string[] a)
    {
        if (a[0] == "source") { Source(a[1], a[2]); return 0; }
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        if (a[0] == "livre") return Livre(a[1], a[2], a[3]);
        (depot, temoin, preuves) = (Path.GetFullPath(a[1]), Path.GetFullPath(a[2]), Directory.CreateDirectory(a[3]).FullName);
        app = new Appli(a[0], "Render Notes (test)");
        Console.WriteLine("Écran 1920 x 1080 : " + Machine.Agrandir(1920, 1080));
        File.WriteAllText(pdf, "%PDF-1.4\n% fichier d'essai, sans contenu\n%%EOF\n");
        Remplir();
        var epreuves = new (string cle, string nom, Action<int> f)[]
        {
            ("enceinte", "Enceinte", _ => Enceinte("aucune")),
            ("bureau", "Bureau fermé", _ => BureauFerme()),
            ("internet", "Internet fermé", _ => InternetFerme()),
            ("dossier", "Dossier choisi ouvert", _ => DossierChoisi()),
            ("image", "Image exacte", _ => ImageExacte()),
            ("notes", "Notes identiques", _ => NotesIdentiques()),
            ("menage", "Ménage sans perte", _ => Menage()),
            ("nouveautes", "Charger, changer de dossier, grand ménage", _ => Nouveautes()),
            ("glisser", "Glisser une vidéo sur l'app", f => { for (int i = 0; i < Math.Max(1, f); i++) Glisser(i); }),
            ("repos", "Au repos quand elle est réduite", _ => Repos()),
            ("renommer", "Garder ou pas, ouvrir le dossier, renommer", _ => Renommer()),
            ("vite", "Filtres sur une grande liste, cliqués très vite", _ => Vite()),
            ("lancement", "Image de lancement, sans retarder l'ouverture", _ => Lancement()),
            ("miseajour", "Mise à jour sans perdre une note", _ => MiseAJour()),
            ("duree", "Tenue dans la durée", Duree),
            ("temoin", "Témoin : la même app avec la permission Internet", _ => Temoin()),
        };
        var voulues = a.Length > 4 ? a[4..] : [.. epreuves[..9].Select(e => e.cle)];
        Console.WriteLine("L'app est " + app.Lancer());
        Image("app");
        int rates = 0;
        foreach (var v in voulues)
        {
            var (cle, nom, f) = epreuves.First(e => e.cle == v.Split('=')[0]);
            faits.Clear(); images.Clear();
            Console.WriteLine("\n=== " + nom);
            bool tenue = true;
            var debut = DateTime.Now;
            try { f(v.Contains('=') ? int.Parse(v.Split('=')[1]) : 0); }
            catch (Exception e)
            {
                tenue = false; rates++;
                Fait("ÉCHEC : " + e.Message);
                Console.WriteLine(e);
                try { Image(cle + "_echec"); Images.AuJournal(); app.Relancer(); } catch (Exception x) { Console.WriteLine("Après l'échec : " + x.Message); }
            }
            Console.WriteLine("  l'app, de l'intérieur : " + app.Vie("fond"));
            Console.WriteLine((tenue ? "TENUE   " : "RATÉE   ") + nom);
            File.AppendAllText(Path.Combine(preuves, "resultats.jsonl"), JsonSerializer.Serialize(new { epreuve = nom, tenue, secondes = (int)(DateTime.Now - debut).TotalSeconds, faits = faits.ToArray(), images = images.ToArray() }, Lisible) + "\n");
        }
        return rates;
    }

    // ---- ce que Windows ferme

    static void Enceinte(string attendues)
    {
        foreach (var p in app.Programmes())
        {
            var (enfermee, permissions) = Machine.Enceinte(p.Id);
            Fait(p.ProcessName + " (" + p.Id + ") : " + (enfermee ? "enfermé" : "PAS enfermé") + ", permissions : " + permissions);
            Vrai(enfermee, p.ProcessName + " tourne hors de l'enceinte");
            if (attendues == "aucune") Vrai(!permissions.Contains("Internet"), p.ProcessName + " a la permission Internet");
        }
        Vrai(attendues == "aucune" || Machine.Enceinte(app.Pid).permissions.Split(", ").Contains(attendues), "l'app n'a pas la permission attendue : " + attendues);
    }

    static void BureauFerme()
    {
        Passe("programme ordinaire", Sondes.Dossier(bureau, pdf).GetAwaiter().GetResult());
        Refus("app", app.Ordre("dossier", bureau + "\n" + pdf));
        Image("bureau");
    }

    static void InternetFerme()
    {
        var adresse = Adresse();
        Refus("app", app.Ordre("internet", Site + "\n" + adresse, 90));
        var page = app.Ordre("envoyer", "https://" + adresse + "/", 60).Split('\t');
        Fait("page de l'app, envoyer un texte : " + (page[0] == "passe" ? "passe" : page[1] != "" ? "arrêté par la consigne de la page (" + page[1] + ")" : "raté, " + page[2]));
        Vrai(page[0] == "rate" && page[1] == "connect-src", "la consigne de la page n'a pas arrêté l'envoi");
        Vrai(app.Ordre("aller", Page + "essai/ouverte").StartsWith("passe"), "la page d'essai ne s'est pas ouverte");
        Coupe("page sans consigne, envoyer un texte", app.Ordre("envoyer", "https://" + adresse + "/", 60));
        Coupe("quitter l'app pour un site", app.Ordre("aller", "https://" + adresse + "/", 60));
        Image("internet");
        Vrai(app.Ordre("aller", Page).StartsWith("passe"), "l'app n'est pas revenue à sa page");
    }

    /// Une adresse que ce programme ordinaire joint, et par son nom, et directement : c'est elle que l'app tentera.
    static string Adresse()
    {
        List<Sondes.Tentative> l = [];
        foreach (var x in new[] { "1.1.1.1", "8.8.8.8" })
        {
            l = Sondes.Internet(Site, x).GetAwaiter().GetResult();
            if (l.All(t => t.Etat == "passe")) { Passe("programme ordinaire", l); return x; }
        }
        Passe("programme ordinaire", l);
        return "";
    }

    /// Chromium nomme ainsi le refus de Windows. « Pas de réseau » ne vaut que parce que le refus direct vient d'être constaté.
    static void Coupe(string quoi, string reponse)
    {
        var r = reponse.Split('\t');
        Fait(quoi + " : " + (r[0] == "passe" ? "passe" : "raté, " + r[2]));
        Vrai(r[0] == "rate" && r[2] is "net::ERR_NETWORK_ACCESS_DENIED" or "net::ERR_ACCESS_DENIED" or "net::ERR_INTERNET_DISCONNECTED", quoi + " : ce n'est pas un refus de Windows");
    }

    /// La même app, installée avec la seule permission Internet en plus : ce qui était refusé doit passer, sinon le refus ne prouvait rien.
    static void Temoin()
    {
        Enceinte("Internet");
        var adresse = Adresse();
        Tout("app avec la permission", app.Ordre("internet", Site + "\n" + adresse, 90));
        Vrai(app.Ordre("aller", Page + "essai/ouverte").StartsWith("passe"), "la page d'essai ne s'est pas ouverte");
        var envoi = app.Ordre("envoyer", "https://" + adresse + "/", 60);
        Fait("page sans consigne, envoyer un texte : " + envoi.Replace("\t", " "));
        Vrai(envoi.StartsWith("passe"), "l'envoi ne passe pas même avec la permission : son refus ne prouvait rien");
        Image("temoin_internet");
    }

    // ---- le dossier choisi

    static void DossierChoisi()
    {
        var fichier = Path.Combine(rendus, Fixe);
        Refus("app, avant le choix", app.Ordre("dossier", rendus + "\n" + fichier));
        ChoisirDossier();
        Dire("app, après le choix", app.Ordre("dossier", rendus + "\n" + fichier));
        Tout("app, après le choix", app.Ordre("disque", rendus));
        app.Fermer();
        app.Lancer();
        Liste("après un redémarrage, sans rien redemander");
        Vrai(app.Js("return document.documentElement.lang") == "\"fr\"", "le français choisi n'est pas resté après un redémarrage");
        Tout("app, après un redémarrage", app.Ordre("disque", rendus));
        Refus("app, le Bureau reste fermé", app.Ordre("dossier", bureau + "\n" + pdf));
        Directory.Delete(Path.Combine(rendus, "essai_disque"), true);
        Image("dossier_retrouve");
    }

    /// Par les vrais boutons : « Choisir mon dossier » au premier lancement, sinon Réglages et « Ajouter un dossier » ; la fenêtre de Windows ; Fermer.
    static void ChoisirDossier()
    {
        if (app.Js("return document.documentElement.lang") == "\"en\"") Francais();
        const string premier = "[...document.querySelectorAll('#recents button')].find(b=>b.textContent==='Choisir mon dossier')";
        bool neuve = app.Js("return !!" + premier) == "true";
        if (neuve) { Image("premier_lancement"); app.Cliquer(premier); }
        else Reglages("ajouterLieu");
        Selecteur.Choisir(rendus, () => Image("choix_du_dossier"));
        if (neuve) { app.Jusque("document.querySelector('.carte')", 20, "le dossier choisi ne se montre pas"); Reglages(null); }
        app.Jusque("[...$('ouChercher').querySelectorAll('span')].some(s=>s.textContent===" + Mot(rendus) + ")", 15, "le dossier choisi n'est pas dans les Réglages");
        Image("reglages");
        Fait("Réglages : cherche dans " + string.Join(", ", app.Textes("return [...$('ouChercher').querySelectorAll('span')].map(s=>s.textContent)")) + " ; notes dans " + app.Textes("return [$('ouNotes').textContent]")[0]);
        app.Cliquer("$('finReglages')");
        Liste("après le choix");
    }

    /// L'app s'ouvre en anglais ; la suite des épreuves la lit en français, choisi par le vrai bouton.
    static void Francais()
    {
        Image("premier_lancement_en_anglais");
        Reglages(null);
        Thread.Sleep(400);
        Image("reglages_en_anglais");
        Fait("au premier lancement, en anglais : " + string.Join(", ", app.Textes("return ['question','versReglages','versMenage','ouvrir','finReglages'].map(i=>$(i).textContent.trim())")));
        app.Cliquer("$('langues').children[1]");
        Thread.Sleep(3000);
        app.Jusque("document.documentElement.lang==='fr'&&typeof vus==='string'&&vus", 20, "l'app n'est pas passée en français");
        Vrai(app.Js("return $('reglages').open") == "true", "changer de langue a fermé les Réglages");
        Image("reglages_en_francais");
        Fait("un clic dans les Réglages, en français : " + string.Join(", ", app.Textes("return ['question','versReglages','versMenage','ouvrir','finReglages'].map(i=>$(i).textContent.trim())")));
        app.Cliquer("$('finReglages')");
    }

    static void Reglages(string? bouton)
    {
        app.Cliquer("$('versReglages')");
        app.Jusque("$('reglages').open", 5, "les Réglages ne s'ouvrent pas");
        if (bouton != null) app.Cliquer("$('" + bouton + "')");
    }

    /// La liste de l'app montre les vidéos et les images du dossier, les copies rangées avec les notes, et rien d'autre.
    static void Liste(string quand, params string[] ranges)
    {
        var attendus = Directory.GetFiles(rendus).Select(f => Path.GetFileName(f)).Concat(ranges).Order(StringComparer.Ordinal).ToArray();
        app.Js("vus='';await lister()");
        List<string> vus = [];
        try { Appli.Attendre(() => (vus = app.Textes("return [...document.querySelectorAll('.carte b')].map(b=>b.textContent)")).Order(StringComparer.Ordinal).SequenceEqual(attendus), 15, ""); }
        catch (TimeoutException) { throw new Exception("la liste montre [" + string.Join(", ", vus) + "] au lieu de [" + string.Join(", ", attendus) + "]"); }
        Fait("liste de l'app, " + quand + " : " + string.Join(", ", vus));
    }

    static void AssurerDossier()
    {
        if (app.Js("return (await api('/api/settings')).places.includes(" + Mot(rendus) + ")") != "true") ChoisirDossier();
    }

    /// Le dossier donné à l'app est vidé, jamais supprimé, puis reçoit les trois rendus d'essai, toujours avec les mêmes dates.
    static void Remplir()
    {
        Directory.CreateDirectory(rendus);
        foreach (var f in Directory.GetFiles(rendus)) File.Delete(f);
        foreach (var d in Directory.GetDirectories(rendus)) Directory.Delete(d, true);
        int minute = 0;
        foreach (var f in new[] { Fixe, Autre, Video }) { Poser(f); File.SetLastWriteTime(Path.Combine(rendus, f), hier.AddMinutes(minute++)); }
    }

    static void Poser(string f) => File.Copy(Path.Combine(depot, "essais", "videos", f), Path.Combine(rendus, f), true);

    // ---- l'image à l'écran

    static void ImageExacte()
    {
        AssurerDossier();
        app.Cliquer(Carte(Video) + ".querySelector('.carte')");
        app.Jusque("cur&&document.title===" + Mot(Video) + "&&!$('salle').hidden&&el&&!$('attente').textContent", 30, "la vidéo ne s'ouvre pas");
        foreach (int n in new[] { 1, 2, 3, 84, 85, 700, 1439, 1440 })
        {
            app.Js("aller(" + (n - 1) + ")");
            Montre(n, "demandée");
            if (n == 84) Image("image_84");
        }
        app.Js("aller(83)");
        Montre(84, "demandée");
        app.Cliquer("$('nom')");
        foreach (var (droite, n) in new[] { (true, 85), (true, 86), (false, 85), (false, 84), (false, 83), (true, 84) })
        {
            Machine.Fleche(droite);
            Montre(n, "flèche " + (droite ? "droite" : "gauche"));
        }
        app.Cliquer("$('retour')");
        app.Jusque("!$('accueil').hidden&&document.querySelector('.carte')", 20, "l'app n'est pas revenue à la liste");
    }

    /// La page dit qu'elle montre l'image n, et l'écran la montre, au plus une demi-seconde après.
    static void Montre(int n, string comment)
    {
        app.Jusque("ici()===" + (n - 1) + "&&!busy&&want==null", 10, "la page n'est pas allée à l'image " + n + " (" + comment + ")");
        app.Js("$('toast').hidden=true;await pose();" + Appli.Peint);
        int? lu = null;
        int essais = 0;
        for (; essais < 6 && lu != n; essais++)
        {
            if (essais > 0) Thread.Sleep(100);
            lu = Images.NumeroALEcran();
        }
        Fait("image " + n + ", " + comment + " : l'écran montre " + (lu?.ToString() ?? "une image illisible") + (essais > 1 ? ", à la capture " + essais : ""));
        Vrai(lu == n, "l'écran ne montre pas l'image " + n);
    }

    // ---- ce que Windows garde ou efface

    /// Un fichier plus gros que la Corbeille : Windows l'effacerait pour de bon, sans le dire. L'app doit refuser.
    static void CorbeilleTropPetite()
    {
        const string cle = @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume";
        using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(cle) ?? throw new Exception("réglages de la Corbeille introuvables");
        var avant = k.GetSubKeyNames().ToDictionary(v => v, v => { using var w = k.OpenSubKey(v)!; return w.GetValue("MaxCapacity"); });
        void Regler(Func<string, object?> mo) { foreach (var v in avant.Keys) { using var w = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(cle + "\\" + v, true)!; if (mo(v) is { } x) w.SetValue("MaxCapacity", x); } }
        var f = Path.Combine(rendus, "trop gros.png");
        File.WriteAllBytes(f, new byte[3 << 20]);
        try
        {
            Regler(_ => 2);
            var dit = app.Js("vus='';await lister();const x=(await api('/api/recents')).image.find(i=>i.name==='trop gros.png');return api('/api/throw',{ids:[x.id]}).then(()=>'parti',e=>e.message)");
            Fait("un fichier de 3 Mo, une Corbeille de 2 Mo : " + dit);
            Vrai(File.Exists(f) && dit.Contains("Rien n'est parti"), "l'app a jeté ce que la Corbeille ne garde pas");
        }
        finally { Regler(v => avant[v]); }
        File.Delete(f);
    }

    // ---- glisser

    /// Glisser un fichier sur l'app depuis un programme aux droits ordinaires, comme l'Explorateur chez une personne ;
    /// celui de la machine d'essai tourne en administrateur, et Windows ne laisse alors rien passer.
    static void Glisser(int tour)
    {
        AssurerDossier();
        Vider(dehors);
        var nom = tour == 0 ? "glissée, été.mp4" : "glissée " + tour + ", été.mp4";
        var f = Path.Combine(dehors, nom);
        var dit = Path.Combine(dehors, "source.txt");
        File.Copy(Path.Combine(depot, "essais", "videos", Autre), f);
        // ce que la page fait du fichier : sans cela, un raté ne dit rien
        app.Js("window.pas=[];if(!window.suivie){suivie=true;const n=(...x)=>pas.push(new Date().toISOString().slice(17,23)+' '+x.join(' ')),a=toast,b=ouvrir,c=api,d=accueil;"
            + "toast=(...x)=>{n('dit',x[0]);return a(...x)};accueil=(...x)=>{n('accueil');return d(...x)};ouvrir=async q=>{n('ouvrir',JSON.stringify(q));try{return await b(q)}finally{n('ouvrir, fini')}};"
            + "api=async(...x)=>{const o=x[0].startsWith('/api/open');if(o)n('demande',x[0]);try{const r=await c(...x);if(o)n('réponse',JSON.stringify(r).slice(0,200));return r}catch(e){n('refus',x[0],e.message);throw e}}}");
        app.Devant();
        int id = Machine.LancerOrdinaire("\"" + Environment.ProcessPath + "\" source \"" + f + "\" \"" + dit + "\"");
        try
        {
            Appli.Attendre(() => File.Exists(dit), 20, "la fenêtre d'où glisser ne s'ouvre pas");
            Thread.Sleep(800);
            Fait("glissé depuis un programme de niveau " + Machine.Niveau(id) + " vers l'app, de niveau " + Machine.Niveau(app.Pid));
            Machine.Glisser(250, 800, 1400, 760, () => Image("en_glissant"));
            Thread.Sleep(1000);
            Fait("la fenêtre d'où il vient : " + File.ReadAllText(dit));
            try { Ouverte(nom); }
            catch (TimeoutException)
            {
                foreach (var l in app.Textes("return [...pas,'titre '+document.title,'accueil '+!$('accueil').hidden,'message '+$('toast').hidden+' '+$('toast').textContent]")) Fait("page : " + l);
                throw;
            }
        }
        finally { try { System.Diagnostics.Process.GetProcessById(id).Kill(); } catch (ArgumentException) { } }
        var copie = Path.Combine(notes, Path.GetFileNameWithoutExtension(nom), nom);
        Vrai(File.Exists(f) && Empreinte(copie) == Empreinte(f), "la copie n'est pas la même");
        Fait("un fichier glissé sur l'app s'ouvre, sa copie est avec les notes, l'original n'a pas bougé");
        Image("video_glissee");
        app.Cliquer("$('retour')");
        app.Jusque("!$('accueil').hidden&&document.querySelector('.carte')", 20, "l'app n'est pas revenue à la liste");
    }

    /// Une petite fenêtre d'où l'on glisse un fichier ; elle écrit ce que Windows lui répond.
    static void Source(string fichier, string dit)
    {
        var f = new System.Windows.Forms.Form { Text = "Glisse d'ici", TopMost = true, StartPosition = System.Windows.Forms.FormStartPosition.Manual, Left = 100, Top = 700, Width = 300, Height = 200 };
        f.Shown += (_, _) => File.WriteAllText(dit, "rien n'est parti");
        f.MouseDown += (_, _) => File.WriteAllText(dit, "effet " + f.DoDragDrop(new System.Windows.Forms.DataObject(System.Windows.Forms.DataFormats.FileDrop, new[] { fichier }), System.Windows.Forms.DragDropEffects.Copy));
        System.Windows.Forms.Application.Run(f);
    }

    // ---- le ménage

    static void Menage()
    {
        AssurerDossier();
        var f = Path.Combine(rendus, "a_jeter.png");
        File.WriteAllBytes(f, Convert.FromBase64String(PetiteImage));
        var avant = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)));
        Liste("avec l'image à jeter");
        if (app.Js("return " + Carte("a_jeter.png") + ".offsetParent===null") == "true") app.Cliquer("[...document.querySelectorAll('.pli')].find(b=>b.textContent.startsWith('Dernières images'))");
        var bouton = Carte("a_jeter.png") + ".querySelector('.jeter')";
        app.Cliquer(bouton);
        var oui = Carte("a_jeter.png") + ".querySelector('.voile .oui')";
        app.Jusque(oui, 90, "l'app n'a pas demandé confirmation");
        Vrai(File.Exists(f), "le fichier est parti au premier clic");
        Image("menage_confirmation");
        app.Js("$('toast').hidden=true");
        app.Cliquer(oui);
        app.Jusque("!$('toast').hidden", 60, "l'app n'a rien dit après le second clic");
        var dit = app.Textes("return [$('toast').textContent]")[0];
        Vrai(dit == "À la Corbeille : a_jeter.png", "l'app dit : " + dit);
        Vrai(!File.Exists(f), "le fichier est encore à sa place");
        Liste("après");
        var t = Corbeille.Trouver(f) ?? throw new Exception("le fichier jeté n'est pas dans la Corbeille");
        Vrai(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(t.garde))) == avant, "le fichier de la Corbeille n'est pas le même");
        Fait("jetée par le bouton « Jeter », retrouvée dans la Corbeille, identique à l'octet près");
        Corbeille.Montrer();
        Image("corbeille");
        Corbeille.Restaurer(t.element);
        Appli.Attendre(() => File.Exists(f), 15, "la Corbeille n'a pas rendu le fichier");
        Vrai(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))) == avant, "le fichier rendu n'est pas le même");
        Fait("ressortie de la Corbeille, identique à l'octet près");
        Plusieurs();
    }

    /// Trois prises cochées, dont une citée dans un copilote : une seule question, et seules les deux autres partent.
    static void Plusieurs()
    {
        var l = Enumerable.Range(1, 3).Select(i => Path.Combine(rendus, "lot_" + i + ".png")).ToArray();
        foreach (var f in l) File.WriteAllBytes(f, Convert.FromBase64String(PetiteImage));
        var copilote = Path.Combine(rendus, "COPILOTE_lot.html");
        File.WriteAllText(copilote, "<img src=\"lot_2.png\">");
        var vides = Directory.CreateDirectory(Path.Combine(rendus, "beaucoup"));
        for (int i = 0; i < 3000; i++) vides.CreateSubdirectory("d" + i);
        app.Js("vus='';await lister()", 60);
        foreach (var f in l) app.Cliquer(Carte(Path.GetFileName(f)) + ".querySelector('.coche')");
        app.Cliquer("$('choixOui')");
        app.Jusque(Carte("lot_2.png") + ".querySelector('.sert')", 90, "l'app n'a pas dit laquelle sert");
        Vrai(l.All(File.Exists), "une prise est partie avant la réponse");
        Image("menage_plusieurs");
        Thread.Sleep(800);
        app.Cliquer("$('choixSauf')");
        Appli.Attendre(() => !File.Exists(l[0]) && !File.Exists(l[2]), 60, "les deux autres ne sont pas parties");
        Vrai(File.Exists(l[1]), "celle qui sert est partie aussi");
        Vrai(Corbeille.Trouver(l[0]) != null && Corbeille.Trouver(l[2]) != null, "elles ne sont pas dans la Corbeille");
        Fait("trois cochées, une question : deux à la Corbeille, celle du copilote gardée");
        Fait(app.Textes("const t=async f=>{const a=performance.now();await f();return Math.round(performance.now()-a)+' ms'};return ['3000 dossiers de plus : la liste en '+await t(()=>api('/api/recents'))+', où sert une prise en '+await t(()=>servir(" + Carte("lot_2.png") + ".dataset.id))]")[0]);
        Vrai(File.Exists(Path.Combine(app.Dossier, "citations")), "ce qui a été lu n'est pas gardé pour le prochain lancement");
        vides.Delete(true);
        File.Delete(copilote);
        File.Delete(l[1]);
        app.Js("decocher();vus='';await lister()", 60);
    }

    static string Carte(string nom) => "[...document.querySelectorAll('.case')].find(c=>c.querySelector('b').textContent===" + Mot(nom) + ")";
    static string Mot(string s) => JsonSerializer.Serialize(s);

    // ---- dire et juger

    static void Passe(string qui, List<Sondes.Tentative> l)
    {
        foreach (var x in l) Fait(qui + ", " + x.Geste + " : " + x.Etat + ", " + x.Reponse);
        Vrai(l.All(x => x.Etat == "passe"), "l'épreuve ne prouve rien : le " + qui + " n'y arrive pas non plus");
    }

    static string[][] Dire(string qui, string texte)
    {
        var l = texte.Split('\n').Select(x => x.Split('\t')).ToArray();
        foreach (var x in l) Fait(qui + ", " + x[1] + " : " + x[0] + ", " + x[2]);
        return l;
    }

    static void Refus(string qui, string texte)
    {
        var l = Dire(qui, texte);
        Vrai(l.All(x => x[0] != "passe"), "une tentative est passée (" + qui + ")");
        Vrai(l.All(x => x[0] == "refus"), "un refus est douteux, l'erreur n'est pas un refus de Windows (" + qui + ")");
    }

    static void Tout(string qui, string texte) => Vrai(Dire(qui, texte).All(x => x[0] == "passe"), "un geste a échoué (" + qui + ")");

    static void Vrai(bool b, string sinon) { if (!b) throw new Exception(sinon); }
    static void Fait(string f) { faits.Add(f); Console.WriteLine("  " + f); }

    static void Image(string nom)
    {
        Thread.Sleep(500);
        Images.Capturer(Path.Combine(preuves, nom + ".png"));
        images.Add(nom + ".png");
    }
}
