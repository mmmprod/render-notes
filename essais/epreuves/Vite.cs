namespace Annoter.Essais;

/// Une grande liste, trois mille dossiers, trente mille images, six cents vidéos : les filtres répondent aussitôt, et cliqués, décliqués, recliqués très vite, seul le dernier choix compte.
static partial class Program
{
    static void Vite()
    {
        const int Dossiers = 3000, Pngs = 30000, Films = 600;
        AssurerDossier();
        Remplir();
        var grand = Path.Combine(rendus, "grand");
        string Chez(int i) => Path.Combine(grand, "d" + i % 60, "s" + i % Dossiers);
        try
        {
            byte[] film = File.ReadAllBytes(Path.Combine(depot, "essais", "videos", Autre)), petit = File.ReadAllBytes(Path.Combine(depot, "essais", "meme", "prise 480.mp4"));
            Parallel.For(0, Dossiers, i => Directory.CreateDirectory(Chez(i)));
            Parallel.For(0, Pngs, i => { var f = Path.Combine(Chez(i), "image_" + i + ".png"); File.WriteAllText(f, "x"); File.SetLastWriteTime(f, hier.AddDays(-30).AddMinutes(-i)); });
            Parallel.For(0, Films, i => { var f = Path.Combine(Chez(i * 7), "film_" + i.ToString("D3") + ".mp4"); File.WriteAllBytes(f, [.. i % 3 == 0 ? petit : film, .. new byte[8 + i]]); File.SetLastWriteTime(f, hier.AddDays(-1).AddMinutes(-i)); });
            app.Js("vus='';await lister()", 120);
            // trente prises jugées ; la recherche des mêmes plans tourne pendant ce temps, comme chez les gens, sans rien reprendre
            app.Js("window.vraie=api;api=(p,...x)=>p.startsWith('/api/look')?Promise.resolve(true):vraie(p,...x);let i=0;for(const v of parcours.video.filter(v=>v.name.startsWith('film_')).slice(0,30)){const r=await api('/api/open',{id:v.id});r.doc.grade={style:'',why:'',decision:['garde','refuse','refait'][i%3],stars:{jeu:1+i%5,lumiere:1+i*2%5}};await api('/api/save?id='+r.id,r.doc);i++}vus='';await lister()", 120);
            Fait("un parcours du disque, ce que coûtait chaque clic : " + app.Js("const t=performance.now();await api('/api/recents?all=1&video=24&image=24');return Math.round(performance.now()-t)", 120) + " ms");
            app.Jusque("!releve&&!aMesurer().length", 120, "les tailles ne se lisent pas toutes");
            var clics = app.Textes("""
                const l=[],n=()=>$('recents').querySelector('.pli small')?.textContent||$('recents').textContent;
                for(const q of ['[data-f=garde]','[data-f=refuse]','[data-f=garde]','#toutMontrer','[data-f=""]','[data-t="480p"]','[data-f=""]','#toutMontrer','#criteres [data-k=jeu]','#criteres [data-k=lumiere]','#toutMontrer']){
                  const t=performance.now(); document.querySelector(q).click(); await new Promise(f=>requestAnimationFrame(()=>setTimeout(f))); l.push(Math.round(performance.now()-t)+' ms, '+q+' : '+n()); await new Promise(f=>setTimeout(f,500)) }
                return l
                """, 60);
            foreach (var c in clics) Fait(c);
            Vrai(clics.All(c => int.Parse(c.Split(' ')[0]) < 400), "un clic met trop longtemps à répondre");
            Fait("en deux secondes : " + app.Js("""
                const t=performance.now(),l=['[data-f=garde]','[data-t="480p"]','#criteres [data-k=jeu]','[data-f=refuse]','#criteres [data-k=lumiere]','[data-f=""]','[data-t="720p"]'].map(q=>document.querySelector(q));let n=0;
                while(performance.now()-t<2000){l[n++%l.length].click();await new Promise(f=>setTimeout(f,12))}
                $('toutMontrer').click();document.querySelector('[data-f=garde]').click();const u=performance.now();await new Promise(f=>requestAnimationFrame(()=>setTimeout(f)));
                const vu=()=>document.querySelectorAll('#recents .carte').length+' cartes, '+document.querySelectorAll('#recents .carte.garde').length+' gardées',a=vu(),ms=Math.round(performance.now()-u);await new Promise(f=>setTimeout(f,3000));
                if(n<40||ms>400||a!=='10 cartes, 10 gardées'||vu()!==a)throw new Error(n+' clics, '+ms+' ms, '+a+', puis '+vu());return n+' clics, le dernier choix à l\'écran en '+ms+' ms : '+a
                """, 60));
            Image("filtres_vite");
            // les mêmes gestes à la vraie souris, sans attendre
            app.Cliquer("$('toutMontrer')");
            for (int i = 0; i < 7; i++) app.Cliquer("document.querySelector('[data-f=refuse]')");
            app.Jusque("document.querySelectorAll('#recents .carte.refuse').length===10&&document.querySelectorAll('#recents .carte').length===10", 5, "sept clics de souris : ce n'est pas le dernier choix qui se montre");
            app.Cliquer("$('meilleures')");
            app.Cliquer("$('criteres').querySelector('[data-k=jeu]')");
            app.Cliquer("$('criteres').querySelector('[data-k=lumiere]')");
            app.Jusque("!$('criteres').hidden&&$('criteres').querySelectorAll('[aria-checked=true]').length===2", 5, "deux critères ne se cochent pas ensemble");
            Image("deux_criteres");
            Fait("à la souris : sept clics de suite, puis deux critères cochés dans le menu resté ouvert : " + app.Textes("return [$('meilleures').textContent]")[0]);
            app.Cliquer("$('meilleures')");
            app.Cliquer("$('toutMontrer')");
        }
        finally
        {
            app.Js("if(window.vraie)api=vraie");
            Remplir();
            app.Js("vus='';await lister()", 120);
        }
    }
}
