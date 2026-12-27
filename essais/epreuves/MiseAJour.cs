using System.Diagnostics;
using System.Text.Json;

namespace Annoter.Essais;

/// Une vraie mise à jour : la version d'avant est installée et a servi, la nouvelle se met par-dessus pendant qu'on écrit dedans. Rien ne doit manquer, ni sur le disque, ni à l'écran.
static partial class Program
{
    static void MiseAJour()
    {
        var neuf = Environment.GetEnvironmentVariable("NOUVEAU") ?? throw new Exception("il manque le paquet de la nouvelle version");
        AssurerDossier();
        Remplir();
        app.Js("vus='';await lister()");
        app.Jusque("!!" + Carte(Video), 20, "la vidéo n'est pas dans la liste");
        Decider(Video, "garde", 4);
        Decider(Autre, "refuse", 2);
        // trente vidéos plus récentes : l'accueil n'en montre que vingt-quatre
        for (int i = 0; i < 30; i++)
        {
            var f = Path.Combine(rendus, $"neuve {i:00}.mp4");
            File.Copy(Path.Combine(rendus, Autre), f);
            File.SetLastWriteTime(f, DateTime.Now.AddMinutes(-i));
        }
        app.Js("await ouvrir({path:" + Mot(Path.Combine(rendus, Video)) + "})");
        Ouverte(Video);
        app.Js("$('raison').value='écrit juste avant la mise à jour';$('raison').dispatchEvent(new Event('input',{bubbles:true}))");
        var avant = app.Js("return (await (await fetch('/api/ping')).text())");
        var reglages = Path.Combine(app.Dossier, "reglages.json");
        var regle = Regle(reglages);
        var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -Command \"Add-AppxPackage -Path '{neuf}' -ForceTargetApplicationShutdown\"") { UseShellExecute = false })!;
        p.WaitForExit();
        Vrai(p.ExitCode == 0, "Windows a refusé la mise à jour");
        var ecrits = Directory.GetFiles(notes, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".tmp")).ToDictionary(f => f, Empreinte);
        Vrai(ecrits.Count > 0, "aucune note avant la mise à jour : l'épreuve ne prouve rien");
        app.Lancer();
        var apres = app.Js("return (await (await fetch('/api/ping')).text())");
        Fait("mise à jour par-dessus, l'app ouverte : " + avant + ", puis " + apres);
        Vrai(avant != apres, "la version n'a pas changé");
        Vrai(ecrits.All(x => File.Exists(x.Key) && Empreinte(x.Key) == x.Value), "un fichier de notes a changé ou disparu");
        Vrai(File.ReadAllText(Path.Combine(notes, Path.GetFileNameWithoutExtension(Video), "NOTES.md")).Contains("écrit juste avant la mise à jour"), "la dernière phrase est perdue");
        Fait(ecrits.Count + " fichiers de notes identiques à l'octet près, la dernière phrase écrite comprise");
        Fait("dossiers, notes et langue dans les réglages : " + (Regle(reglages) == regle ? "identiques" : regle + " puis " + Regle(reglages)));
        Vrai(Regle(reglages) == regle, "les réglages ont changé");
        app.Js("if($('accueil').hidden) $('retour').click()");
        app.Jusque("!$('accueil').hidden&&!liste&&document.querySelectorAll('.carte').length>20", 20, "la liste ne revient pas");
        var vues = app.Textes("return ['" + Video + "','" + Autre + "'].map(n=>[...document.querySelectorAll('.case')].find(c=>c.querySelector('b').textContent===n)).map(c=>c?c.querySelector('.avis').textContent:'ABSENTE')");
        app.Js("[...document.querySelectorAll('.case')].at(-1).scrollIntoView()");
        Image("apres_mise_a_jour");
        Fait("les deux rendus notés, sur l'accueil : " + string.Join(" | ", vues));
        Vrai(vues.All(v => v.Contains('★')), "un rendu noté n'est plus sur l'accueil après la mise à jour");
        app.Js("$('accueil').scrollTop=0");
        app.Jusque("[...document.querySelectorAll('.vue')].slice(0,20).every(v=>v.querySelector('img[src^=\"/vignette/\"]')&&v.querySelector('.def'))", 90, "les images des vidéos ne sont pas gardées");
        app.Relancer();
        app.Js("if($('accueil').hidden) $('retour').click()");
        app.Jusque("!$('accueil').hidden&&!liste&&document.querySelectorAll('.carte').length>20", 20, "la liste ne revient pas");
        var gardees = app.Textes("const l=[...document.querySelectorAll('.vue')].slice(0,20), noires=[]; for(const v of l){ const m=v.querySelector('img[src^=\"/vignette/\"]'); if(!m) return ['une vidéo se rouvre']; await m.decode(); const c=document.createElement('canvas'), g=c.getContext('2d'); c.width=c.height=32; g.drawImage(m,0,0,32,32); if(!g.getImageData(0,0,32,32).data.some((x,i)=>i%4<3&&x>60)) noires.push('noire') } return [l.length+' images gardées',noires.length+' noires',l[0].querySelector('.def').textContent]");
        Image("images_gardees");
        Fait("app relancée, la liste : " + string.Join(", ", gardees));
        Vrai(gardees.Count() == 3 && gardees.ElementAt(1) == "0 noires", "les images gardées ne servent pas");
    }

    static string Regle(string f)
    {
        var o = JsonDocument.Parse(File.ReadAllText(f)).RootElement;
        return string.Join(" ; ", new[] { "lang", "notes", "places" }.Select(k => k + " " + (o.TryGetProperty(k, out var v) ? v.GetRawText() : "rien")));
    }
}
