using System.Security.Cryptography;

namespace Annoter.Essais;

/// Ce que l'app complète ajoute à l'essai, par les vrais boutons et les vraies fenêtres de Windows :
/// charger une vidéo de n'importe quel dossier, ranger les notes ailleurs, jeter une suite d'images d'un coup.
static partial class Program
{
    const string Dehors = "du dehors, été.mp4";
    static string dehors => Path.Combine(Path.GetDirectoryName(rendus)!, "Dehors");
    static string ailleurs => Path.Combine(Path.GetDirectoryName(rendus)!, "Ailleurs");

    static void Nouveautes()
    {
        AssurerDossier();
        Remplir();
        Vider(dehors);
        Vider(ailleurs);
        Charger();
        SecondDossier();
        EffacerPourDeBon();
        Passage();
        GrandMenage();
        CorbeilleTropPetite();
        NotesAilleurs();
        MemePlan();
    }

    static void Vider(string d)
    {
        if (Directory.Exists(d)) Directory.Delete(d, true);
        Directory.CreateDirectory(d);
    }

    /// Le bouton violet : une vidéo que l'app n'a jamais vue, prise hors de ses dossiers.
    static void Charger()
    {
        var f = Path.Combine(dehors, Dehors);
        File.Copy(Path.Combine(depot, "essais", "videos", Autre), f);
        Refus("app, le dossier du dehors est fermé", app.Ordre("dossier", dehors + "\n" + f));
        app.Cliquer("$('ouvrir')");
        Selecteur.Choisir(f, () => Image("choix_de_la_video"), true);
        Ouverte(Dehors);
        app.Js("$('texte').value='Vue dehors, rangée dedans';$('texte').dispatchEvent(new Event('input',{bubbles:true}))");
        app.Cliquer("$('ajouter')");
        app.Js("await new Promise(f=>setTimeout(f,700));await flush();while(enCours||saveT)await new Promise(f=>setTimeout(f,30))");
        Image("video_chargee");
        var copie = Path.Combine(notes, Path.GetFileNameWithoutExtension(Dehors), Dehors);
        Vrai(File.Exists(copie) && Empreinte(copie) == Empreinte(f), "la copie n'est pas rangée avec les notes, ou n'est pas la même");
        Vrai(File.ReadAllText(Path.Combine(Path.GetDirectoryName(copie)!, "NOTES.md")).Contains("Vue dehors, rangée dedans"), "la note n'est pas à côté de la copie");
        Fait("chargée par le bouton violet : la copie est avec les notes, identique à l'octet près, et l'originale n'a pas bougé");
        app.Cliquer("$('retour')");
        app.Jusque("!$('accueil').hidden&&document.querySelector('.carte')", 20, "l'app n'est pas revenue à la liste");
    }

    static void Ouverte(string nom) => app.Jusque("cur&&document.title===" + Mot(nom) + "&&!$('salle').hidden&&el&&!$('attente').textContent", 30, "la vidéo ne s'ouvre pas");

    /// « Ajouter un dossier » dans les réglages : la vidéo d'un autre endroit se montre avec les autres. Puis on le retire.
    static void SecondDossier()
    {
        const string La = "autre endroit.mp4";
        File.Copy(Path.Combine(depot, "essais", "videos", Autre), Path.Combine(ailleurs, La), true);
        app.Cliquer("$('versReglages')");
        app.Jusque("$('reglages').open", 10, "les réglages ne s'ouvrent pas");
        app.Cliquer("$('ajouterLieu')");
        Selecteur.Choisir(ailleurs, () => { });
        app.Jusque("lieux.length===2&&[...document.querySelectorAll('.carte b')].some(b=>b.textContent===" + Mot(La) + ")", 30, "le second dossier ne se montre pas");
        Image("deux_dossiers");
        Fait("second dossier ajouté dans les réglages, ses vidéos sont dans la liste : " + app.Textes("return [[...document.querySelectorAll('#ouChercher span')].map(x=>x.textContent).join(' ; ')]")[0]);
        app.Cliquer("$('finReglages')");
        app.Js("await reglages({places:[" + Mot(rendus) + "]},true)");
        Liste("un seul dossier de nouveau", Dehors);
        // « Changer » : l'autre dossier à la place du premier, puis le premier de nouveau ; seule la copie rangée avec les notes reste entre les deux
        void Changer(string vers, string image)
        {
            app.Cliquer("$('versReglages')");
            app.Jusque("$('reglages').open", 10, "les réglages ne s'ouvrent pas");
            app.Cliquer("$('ouChercher').querySelector('button')");
            Selecteur.Choisir(vers, () => { });
            app.Jusque("lieux.length===1&&lieux[0]===" + Mot(vers), 30, "« Changer » n'a pas changé le dossier");
            Image(image);
            app.Cliquer("$('finReglages')");
        }
        Changer(ailleurs, "dossier_change");
        app.Jusque("[...document.querySelectorAll('.carte b')].map(b=>b.textContent).sort().join('|')===" + Mot(string.Join("|", new[] { La, Dehors }.Order(StringComparer.Ordinal))), 20, "la liste ne se limite pas au nouveau dossier");
        Fait("« Changer » : la liste ne montre plus que le nouveau dossier, et la vidéo chargée");
        Changer(rendus, "dossier_remis");
        File.Delete(Path.Combine(ailleurs, La));
        Liste("le premier dossier remis", Dehors);
    }

    /// Clic droit sur une prise, puis « Effacer du disque » : rien avant l'avertissement, et rien dans la Corbeille après.
    static void EffacerPourDeBon()
    {
        var f = Path.Combine(rendus, "a_effacer.mp4");
        File.Copy(Path.Combine(depot, "essais", "videos", Autre), f, true);
        Liste("avec la prise à effacer", Dehors);
        var carte = Carte("a_effacer.mp4") + ".querySelector('.carte')";
        app.Cliquer(carte, true);
        app.Jusque("!$('menu').hidden", 10, "le clic droit n'ouvre pas le menu");
        Image("effacer_menu");
        app.Cliquer("$('menuEffacer')");
        app.Jusque("$('effacer').open&&!$('effacerOui').disabled", 90, "l'app n'a pas prévenu");
        Image("effacer_avertissement");
        Vrai(File.Exists(f), "la prise est partie avant l'avertissement");
        app.Cliquer("$('effacerNon')");
        app.Jusque("!$('effacer').open", 10, "« Annuler » ne referme pas l'avertissement");
        Vrai(File.Exists(f), "la prise est partie malgré « Annuler »");
        app.Cliquer(carte, true);
        app.Cliquer("$('menuEffacer')");
        app.Jusque("$('effacer').open&&!$('effacerOui').disabled", 90, "l'app n'a pas prévenu la seconde fois");
        app.Cliquer("$('effacerOui')");
        app.Jusque("!$('toast').hidden", 30, "l'app n'a rien dit");
        var dit = app.Textes("return [$('toast').textContent]")[0];
        Vrai(dit == "Effacé du disque : a_effacer.mp4", "l'app dit : " + dit);
        Vrai(!File.Exists(f), "la prise est encore sur le disque");
        Vrai(Corbeille.Trouver(f) == null, "la prise est dans la Corbeille au lieu d'être effacée");
        Liste("après l'effacement", Dehors);
        Fait("clic droit, avertissement, effacée du disque ; rien dans la Corbeille");
    }

    /// Glisser sur la frise montre aussitôt la bonne image ; puis In, Out, « Parfait », à la souris.
    static void Passage()
    {
        app.Cliquer(Carte(Video) + ".querySelector('.carte')");
        Ouverte(Video);
        app.Jusque("reserve.filter(Boolean).length===pts.length", 60, "la réserve d'images ne se remplit pas");
        Fait("réserve d'images prête, toute la vidéo ; pendant un glissé de deux secondes, " + app.Js("""
            const P=$('piste'),r=P.getBoundingClientRect(),dire=(t,u)=>P.dispatchEvent(new PointerEvent(t,{bubbles:true,pointerId:1,button:0,buttons:t==='pointerup'?0:1,clientX:r.left+u*r.width,clientY:r.top+20}));
            const [a,b]=[P.setPointerCapture,P.hasPointerCapture];P.setPointerCapture=()=>{};P.hasPointerCapture=()=>true;let n=0,bons=0,t0=performance.now();dire('pointerdown',0);
            while(performance.now()-t0<2000){dire('pointermove',(performance.now()-t0)/2000);await new Promise(f=>requestAnimationFrame(f));await new Promise(f=>setTimeout(f));n++;if(apercu&&Math.abs(apercu.i-ici())<=2)bons++}
            dire('pointerup',1);P.setPointerCapture=a;P.hasPointerCapture=b;await pose();if(bons<n*.8)throw new Error('elle suit mal : '+bons+' sur '+n);return bons+' images sur '+n+' suivent la souris'
            """));
        app.Js("aller(99);await pose()");
        app.Cliquer("$('in')");
        app.Js("aller(239);await pose()");
        app.Cliquer("$('out')");
        app.Jusque("!$('verdict').hidden&&!$('passage').hidden", 10, "la ligne violette n'est pas là");
        Image("in_out");
        app.Cliquer("$('parfait')");
        app.Js("await new Promise(f=>setTimeout(f,700));await flush();while(enCours||saveT)await new Promise(f=>setTimeout(f,30))");
        Image("passage_parfait");
        var texte = File.ReadAllText(Path.Combine(notes, Path.GetFileNameWithoutExtension(Video), "NOTES.md"));
        Vrai(texte.Contains("image 100, ") && texte.Contains("jusqu'à l'image 240, ") && texte.Contains(", passage parfait"), "le passage n'est pas dans les notes");
        Fait("In à l'image 100, Out à l'image 240, « Parfait » : c'est dans les notes");
        app.Cliquer("$('retour')");
        app.Jusque("!$('accueil').hidden&&document.querySelector('.carte')", 20, "l'app n'est pas revenue à la liste");
    }

    /// Deux suites de 24 vieilles images. Un texte cite toutes les images de la seconde : elle doit rester entière.
    static void GrandMenage()
    {
        var png = Convert.FromBase64String(PetiteImage);
        foreach (var d in new[] { "suite", "gardée" })
            for (int i = 1; i <= 24; i++)
            {
                var f = Path.Combine(Directory.CreateDirectory(Path.Combine(rendus, d)).FullName, d + "_" + i.ToString("D3") + ".png");
                File.WriteAllBytes(f, png);
                File.SetLastWriteTime(f, DateTime.Now.AddDays(-40).AddSeconds(i));
            }
        foreach (var d in new[] { "suite", "gardée" }) Directory.SetLastWriteTime(Path.Combine(rendus, d), DateTime.Now.AddDays(-40));
        File.WriteAllText(Path.Combine(rendus, "copilote.md"), "La planche du plan 3 part de chacune de ces images, dans cet ordre et sans en sauter une seule : " + string.Join(", ", Enumerable.Range(1, 24).Select(i => "gardée_" + i.ToString("D3") + ".png")));
        static string Lot(string d) => "[...document.querySelectorAll('#menage .lot')].find(c=>c.querySelector('b').textContent===" + Mot(Path.Combine(rendus, d)) + ")";
        var bouton = Lot("suite") + ".querySelectorAll('button')[1]";
        app.Cliquer("$('versMenage')");
        app.Jusque(Lot("suite"), 60, "l'app ne propose rien à jeter");
        Fait("proposé : " + string.Join(" | ", app.Textes("return [...document.querySelectorAll('#menage .lot')].map(c=>[...c.children].slice(1).map(x=>x.innerText.replace(/\\s+/g,' ')).join(', '))")));
        Vrai(app.Js("return " + Lot("gardée") + ".querySelectorAll('button').length") == "1", "l'app propose aussi de jeter la suite citée");
        app.Cliquer(bouton);
        Image("grand_menage");
        Vrai(Directory.GetFiles(Path.Combine(rendus, "suite")).Length == 24, "des images sont parties au premier clic");
        app.Cliquer(bouton);
        Appli.Attendre(() => Directory.GetFiles(Path.Combine(rendus, "suite")).Length == 0, 60, "les images sont encore là");
        app.Jusque("!$('toast').hidden&&$('toast').textContent.includes('Corbeille')", 20, "l'app n'a rien dit");
        Vrai(Directory.GetFiles(Path.Combine(rendus, "gardée")).Length == 24, "une image citée est partie");
        Vrai(Enumerable.Range(1, 24).All(i => Corbeille.Trouver(Path.Combine(rendus, "suite", "suite_" + i.ToString("D3") + ".png")) != null), "une image jetée n'est pas dans la Corbeille");
        Fait("24 images jetées d'un coup, toutes dans la Corbeille ; les 24 images citées n'ont pas bougé");
        Machine.FermerExplorateurs();
        app.Devant();
        app.Cliquer("$('corbeille')");
        Appli.Attendre(Machine.ExplorateurOuvert, 15, "la Corbeille ne s'est pas ouverte");
        Thread.Sleep(1500);
        Image("corbeille_ouverte");
        Machine.FermerExplorateurs();
        app.Devant();
        Fait("« Ouvrir la Corbeille » l'ouvre dans l'Explorateur");
        Directory.Delete(Path.Combine(rendus, "suite"), true);
        Directory.Delete(Path.Combine(rendus, "gardée"), true);
        File.Delete(Path.Combine(rendus, "copilote.md"));
        app.Cliquer("$('finMenage')");
        app.Jusque("!$('accueil').hidden", 10, "l'app n'est pas revenue à la liste");
    }

    /// Les notes changent de dossier, l'app est fermée puis rouverte, et elles reviennent.
    static void NotesAilleurs()
    {
        var avant = Contenu(notes);
        Vrai(avant.Count >= 3, "l'épreuve ne prouve rien : pas assez de notes à déplacer");
        Changer(ailleurs, "notes_ailleurs");
        var la = Path.Combine(ailleurs, "NOTES_RENDUS");
        Pareil(avant, Contenu(la));
        Vrai(Directory.GetFileSystemEntries(notes) is [var seul] && File.ReadAllText(seul).Contains(la), "il reste des notes dans l'ancien dossier, ou il ne dit pas où elles sont");
        Fait(avant.Count + " fichiers de notes déplacés, aucun perdu, aucun changé");
        app.Fermer();
        app.Lancer();
        Liste("après un redémarrage, notes ailleurs", Dehors);
        Vrai(app.Js("return (await api('/api/settings')).notes") == Mot(la), "après un redémarrage, l'app a oublié où sont les notes");
        Tout("app, le nouveau dossier des notes", app.Ordre("disque", ailleurs));
        Changer(rendus, null);
        Pareil(avant, Contenu(notes));
        Fait("revenues à leur place, les mêmes");
    }

    /// La même prise en 480p et en 1080p : la note donnée à l'une se retrouve sur l'autre, vue par le vrai lecteur de Windows ; une autre sortie du même texte n'a rien.
    static void MemePlan()
    {
        string[] prises = ["prise 480", "prise 1080", "autre sortie"];
        foreach (var n in prises) File.Copy(Path.Combine(depot, "essais", "meme", n + ".mp4"), Path.Combine(rendus, n + ".mp4"), true);
        Liste("avec la même prise en deux définitions", Dehors);
        app.Js("const id=(await api('/api/recents?video=99')).video.find(x=>x.name==='prise 480.mp4').id,r=await api('/api/open',{id});r.doc.grade={style:'',why:'',decision:'garde',stars:{lumiere:4}};await api('/api/save?id='+r.id,r.doc);vus='';await lister()");
        app.Jusque(Carte("prise 1080.mp4") + "?.querySelector('.de')", 60, "la 1080p n'a pas repris la note de la 480p");
        app.Jusque("!jumelle", 60, "la comparaison ne finit pas");
        Image("meme_plan");
        var vues = app.Textes("return " + System.Text.Json.JsonSerializer.Serialize(prises) + ".map(n=>[...document.querySelectorAll('.case')].find(c=>c.querySelector('b').textContent===n+'.mp4').innerText.replace(/\\s+/g,' '))");
        Fait("même plan : " + string.Join(" | ", vues));
        Fait("l'image donnée par le lecteur : " + app.Js("const v=document.createElement('video');v.muted=true;v.src='/media/'+(await api('/api/recents?video=99')).video.find(x=>x.name==='prise 480.mp4').id;v.preload='auto';await new Promise(f=>v.onloadeddata=f);const i=await imageDe(v),d=i.format+', norme '+i.colorSpace.matrix;i.close();vider(v);return d"));
        Vrai(vues[1].Contains("★ 4") && vues[1].Contains("prise 480.mp4"), "la note reprise ne se voit pas");
        Vrai(!vues[2].Contains("★") && !vues[2].Contains("prise 480"), "une autre sortie a reçu la note, ou la question");
        Vrai(!Directory.Exists(Path.Combine(notes, "autre sortie")), "une autre sortie a des notes");
        foreach (var n in prises) { File.Delete(Path.Combine(rendus, n + ".mp4")); if (Directory.Exists(Path.Combine(notes, n))) Directory.Delete(Path.Combine(notes, n), true); }
        Liste("sans elles", Dehors);
    }

    static void Changer(string vers, string? image)
    {
        Reglages("changerNotes");
        Selecteur.Choisir(vers, () => { });
        app.Jusque("$('ouNotes').textContent===" + Mot(Path.Combine(vers, "NOTES_RENDUS")), 30, "le dossier des notes n'a pas changé");
        if (image != null) Image(image);
        app.Cliquer("$('finReglages')");
    }

    /// Les textes de notes disent où ils sont : seuls ces chemins ont le droit de changer.
    static Dictionary<string, string> Contenu(string d) => Directory.GetFiles(d, "*", SearchOption.AllDirectories).Where(f => Path.GetFileName(f) != "INDEX.md")
        .ToDictionary(f => Path.GetRelativePath(d, f), f => Path.GetExtension(f) is ".md" or ".json" ? File.ReadAllText(f).Replace(d.Replace("\\", "\\\\"), "ICI").Replace(d, "ICI") : Empreinte(f));

    static void Pareil(Dictionary<string, string> a, Dictionary<string, string> b)
    {
        foreach (var (f, v) in a) Vrai(b.TryGetValue(f, out var w) && w == v, "perdu ou changé : " + f);
        Vrai(a.Count == b.Count, "des fichiers en trop : " + string.Join(", ", b.Keys.Except(a.Keys)));
    }

    static string Empreinte(string f) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)));
}
