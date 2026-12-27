using System.Text.Json;

namespace Annoter.Essais;

/// Garder, ne pas garder, refaire ; puis, depuis une prise cochée, ouvrir son dossier et la renommer, par les vrais boutons et l'Explorateur de Windows.
static partial class Program
{
    const string Neuf = "Le père crie, plan 3";

    static void Renommer()
    {
        AssurerDossier();
        Remplir();
        app.Js("vus='';await lister()");
        app.Jusque("!!" + Carte(Video), 20, "la vidéo n'est pas dans la liste");
        Decider(Video, "garde", 4);
        Decider(Autre, "refuse", 2);
        var vues = app.Textes("return ['" + string.Join("','", new[] { Video, Autre }) + "'].map(n=>[...document.querySelectorAll('.case')].find(c=>c.querySelector('b').textContent===n)).map(c=>c.querySelector('.carte').className+' '+c.querySelector('.avis').textContent)");
        Image("garde_et_pas_garde");
        Fait("sur les vignettes : " + string.Join(" | ", vues));
        Vrai(vues[0].Contains("garde") && vues[0].Contains("★ 4") && vues[1].Contains("refuse") && vues[1].Contains("★ 2"), "le choix ou la note manque sur une vignette");

        // la note de l'une se colle sur l'autre, après un oui puisqu'elle est déjà notée
        app.Js(Carte(Video) + ".querySelector('.carte').dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true})); $('menuCopier').click()");
        app.Jusque("copiee", 10, "la note ne se copie pas");
        app.Js(Carte(Autre) + ".querySelector('.carte').dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true})); $('menuColler').click()");
        app.Jusque("$('coller').open", 10, "coller sur une vidéo déjà notée ne demande rien");
        Image("coller_demande");
        app.Js("$('collerOui').click()");
        app.Jusque(Carte(Autre) + ".querySelector('.avis').textContent.includes('★ 4')", 10, "la note collée n'est pas sur la vignette");
        Fait("note de la première collée sur la deuxième, après la question");

        // le dossier s'ouvre dans l'Explorateur, la vidéo sélectionnée
        // Sur une machine qui vient de démarrer, la toute première demande ouvre le bon dossier sans rien y sélectionner ; toutes les suivantes sélectionnent,
        // même l'app ou l'Explorateur relancés (mesuré cinq fois). La première ne compte donc que pour l'ouverture.
        app.Devant();
        Cocher(Video);
        app.Cliquer("$('choixOu')");
        Appli.Attendre(Machine.ExplorateurOuvert, 20, "l'Explorateur ne s'ouvre pas");
        Thread.Sleep(3000);
        Machine.FermerExplorateurs();
        app.Devant();
        app.Js("decocher()");
        Cocher(Video);
        app.Cliquer("$('choixOu')");
        string vu = "";
        try { Appli.Attendre(() => (vu = Selection()) != "", 20, ""); }
        catch (TimeoutException) { Fait("rien de sélectionné ; fenêtre de l'Explorateur : " + Machine.ExplorateurOuvert() + " ; vues : " + fenetres + " ; l'app dit : " + app.Js("return $('toast').hidden?'rien':$('toast').textContent")); }
        Thread.Sleep(1200);
        Image("dossier_ouvert");
        Fait("« Ouvrir le dossier » : sélectionné dans l'Explorateur, " + vu);
        bool bonne = vu == Path.Combine(rendus, Video);

        // renommée pendant que l'Explorateur la montre
        app.Devant();
        var empreinte = Empreinte(Path.Combine(rendus, Video));
        Nommer(Neuf);
        Image("renommer");
        app.Cliquer("$('renommerOui')");
        app.Jusque("!$('renommer').open&&!!" + Carte(Neuf + ".mp4"), 30, "la prise n'a pas pris son nouveau nom");
        var d = Path.Combine(notes, Neuf);
        Vrai(File.Exists(Path.Combine(rendus, Neuf + ".mp4")) && !File.Exists(Path.Combine(rendus, Video)) && Empreinte(Path.Combine(rendus, Neuf + ".mp4")) == empreinte, "la vidéo renommée n'est pas la même");
        var texte = File.ReadAllText(Path.Combine(d, "NOTES.md"));
        Vrai(!Directory.Exists(Path.Combine(notes, Path.GetFileNameWithoutExtension(Video))) && texte.Contains(Video) && texte.Contains("4") && File.ReadAllText(Path.Combine(notes, "INDEX.md")).Contains(Video), "les notes n'ont pas suivi, ou l'ancien nom n'y est plus");
        Fait("renommée, identique à l'octet près ; ses notes l'ont suivie, l'ancien nom est écrit dedans et dans l'index");

        // seules les majuscules changent : pour Windows c'est le même nom
        Cocher(Neuf + ".mp4");
        Nommer(Neuf.ToUpperInvariant());
        app.Cliquer("$('renommerOui')");
        app.Jusque("!$('renommer').open&&!!" + Carte(Neuf.ToUpperInvariant() + ".mp4"), 30, "changer les majuscules ne marche pas");
        Vrai(Directory.GetFiles(rendus).Select(Path.GetFileName).Contains(Neuf.ToUpperInvariant() + ".mp4") && Directory.GetDirectories(notes).Select(Path.GetFileName).Contains(Neuf.ToUpperInvariant()), "les majuscules n'ont pas changé sur le disque");
        Fait("changer seulement les majuscules marche aussi");

        // tenue par un autre programme : rien ne bouge, et c'est dit
        var tenue = Path.Combine(rendus, Autre);
        using (new FileStream(tenue, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Cocher(Autre);
            Nommer("jamais");
            app.Cliquer("$('renommerOui')");
            app.Jusque("$('renommerDit').textContent!==''", 30, "l'app ne dit rien d'une vidéo tenue par un autre programme");
            Fait("tenue par un autre programme : " + app.Js("return $('renommerDit').textContent"));
        }
        Vrai(File.Exists(tenue) && !File.Exists(Path.Combine(rendus, "jamais.mp4")) && File.Exists(Path.Combine(notes, Path.GetFileNameWithoutExtension(Autre), "notes.json")), "quelque chose a bougé alors que le nom n'a pas changé");
        app.Cliquer("$('renommerNon')");
        app.Js("decocher()");
        Machine.FermerExplorateurs();
        app.Devant();
        File.Move(Path.Combine(rendus, Neuf.ToUpperInvariant() + ".mp4"), Path.Combine(rendus, Video)); // comme avant, pour les épreuves d'après
        app.Js("vus='';await lister()");
        Vrai(bonne, "l'Explorateur n'a pas sélectionné la vidéo cochée");
    }

    static void Decider(string nom, string choix, int etoiles)
    {
        app.Cliquer(Carte(nom) + ".querySelector('.carte')");
        Ouverte(nom);
        app.Cliquer("document.querySelector('#decision ." + choix + "')");
        app.Cliquer("document.querySelectorAll('.critere[data-k=decor] button')[" + (etoiles - 1) + "]");
        app.Js("await new Promise(f=>setTimeout(f,600));await flush()");
        if (choix == "garde") Image("trois_boutons");
        app.Cliquer("$('retour')");
        app.Jusque("!$('accueil').hidden&&!liste&&!!" + Carte(nom), 20, "l'app n'est pas revenue à la liste");
    }

    static void Cocher(string nom)
    {
        app.Js("decocher();" + Carte(nom) + ".scrollIntoView({block:'center'})");
        app.Cliquer(Carte(nom) + ".querySelector('.coche')");
        app.Jusque("coches.size===1&&!$('choix').hidden", 5, "la prise ne se coche pas");
    }

    static void Nommer(string nom)
    {
        app.Cliquer("$('choixNom')");
        app.Jusque("$('renommer').open", 5, "la fenêtre du nouveau nom ne s'ouvre pas");
        app.Js("$('nouveauNom').value=" + JsonSerializer.Serialize(nom));
    }

    static string fenetres = "";

    /// Ce qui est sélectionné dans les fenêtres de l'Explorateur ; vide s'il n'y en a pas.
    static string Selection()
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        var l = new List<string>();
        fenetres = "";
        try
        {
            dynamic toutes = shell.Windows();
            for (int i = 0; i < (int)toutes.Count; i++)
            {
                dynamic f = toutes.Item(i);
                if (f == null) continue;
                dynamic choix = f.Document.SelectedItems();
                fenetres += (string)f.LocationURL + " (" + (int)choix.Count + ") ";
                for (int k = 0; k < (int)choix.Count; k++) l.Add((string)choix.Item(k).Path);
            }
        }
        catch (Exception e) { fenetres += e.GetType().Name + " " + e.Message; } // la fenêtre s'ouvre encore
        return string.Join(" | ", l);
    }
}
