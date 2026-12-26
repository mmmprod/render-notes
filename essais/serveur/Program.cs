using System.Net;
using Annoter;

// Ne sert qu'aux essais : le même noyau que l'app, derrière un petit serveur local, pour le jouer dans un navigateur.
// Dans l'app il n'y a ni serveur ni port : l'écran web demande tout directement au noyau.
var maison = Environment.GetEnvironmentVariable("HOME")!;
string? Donne(string nom) => Environment.GetEnvironmentVariable("ANNOTER_" + nom);
var disque = new DisqueOrdinaire(Donne("BIN") ?? "", [maison + "/.cache", .. (Donne("DONNES") ?? Donne("FOLDER") ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries)], Donne("PANNE"), long.Parse(Donne("PLACE") ?? "1000000000000"));
var noyau = new Noyau(disque, maison + "/.cache/essai/reglages.json", maison, new Fenetres(Donne("FOLDER"), Donne("PICK")));
// Les essais comparent tout à la 1.5, qui ne parle que français. LANGUE vide : comme chez quelqu'un, rien n'est choisi pour lui.
if ((Donne("LANGUE") ?? "fr") is { Length: > 0 } l) noyau.Repondre(new Demande("POST", "/api/settings", "", null, System.Text.Encoding.UTF8.GetBytes("{\"lang\":\"" + l + "\"}")));
using var ecoute = new HttpListener();
int port = 20000 + Random.Shared.Next(20000);
ecoute.Prefixes.Add($"http://127.0.0.1:{port}/");
ecoute.Start();
Console.WriteLine($"http://127.0.0.1:{port}/");
while (true)
{
    var c = await ecoute.GetContextAsync();
    _ = Task.Run(async () =>
    {
        try
        {
            var corps = new MemoryStream();
            await c.Request.InputStream.CopyToAsync(corps);
            var u = c.Request.Url!;
            var r = noyau.Repondre(new Demande(c.Request.HttpMethod, Uri.UnescapeDataString(u.AbsolutePath), u.Query, c.Request.Headers["Range"], corps.ToArray()));
            c.Response.StatusCode = r.Code;
            c.Response.ContentType = r.Type;
            c.Response.Headers["Cache-Control"] = "no-store";
            if (r.Plage != null) { c.Response.Headers["Accept-Ranges"] = "bytes"; c.Response.Headers["Content-Range"] = r.Plage; }
            if (r.Code != 204) await c.Response.OutputStream.WriteAsync(r.Corps);
            c.Response.Close();
        }
        catch (HttpListenerException) { } // la page a changé d'avis
        catch (Exception e) { Console.Error.WriteLine(e); c.Response.Abort(); }
    });
}
