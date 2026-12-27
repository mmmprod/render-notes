using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Windows.ApplicationModel.DataTransfer.DragDrop.Core;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.UI.Xaml.Controls;

namespace Annoter;

/// Une seule page : l'écran web. Tout ce qu'il demande est servi par l'app elle-même, sans réseau ni port.
public sealed partial class Ecran : Page
{
    const string Site = "https://annoter.example/";
    const string Consigne = "default-src 'self' 'unsafe-inline' data: blob:; frame-ancestors 'none'";
    Noyau noyau = null!;
    Fenetres fenetres = null!;
    bool libre; // l'essai seul s'en sert, pour tenter une sortie

    public Ecran()
    {
        InitializeComponent();
        // la barre de la fenêtre dans le même métal que l'écran, au lieu du blanc de Windows
        static Windows.UI.Color Gris(byte g) => Windows.UI.Color.FromArgb(255, g, g, g);
        var barre = Windows.UI.ViewManagement.ApplicationView.GetForCurrentView().TitleBar;
        barre.BackgroundColor = barre.InactiveBackgroundColor = barre.ButtonBackgroundColor = barre.ButtonInactiveBackgroundColor = Gris(0x2b);
        barre.ForegroundColor = barre.ButtonForegroundColor = barre.ButtonHoverForegroundColor = barre.ButtonPressedForegroundColor = Gris(0xf3);
        barre.InactiveForegroundColor = barre.ButtonInactiveForegroundColor = Gris(0xa0);
        barre.ButtonHoverBackgroundColor = Gris(0x4a); barre.ButtonPressedBackgroundColor = Gris(0x1c);
#if ESSAI
        Chronometrer();
#endif
        Loaded += async (_, _) => { _ = Secours(); await Ouvrir(); };
    }

    /// L'image de lancement s'efface dès que la page dit que sa liste est là : rien ne l'attend. Puis elle rend sa mémoire.
    async void Decouvrir()
    {
        Lancement.Opacity = 0;
        await Task.Delay(400);
        Fond.Children.Remove(Lancement);
    }

    /// Une page qui ne dit rien ne doit pas rester cachée.
    async Task Secours() { await Task.Delay(10000); Decouvrir(); }

    async Task Ouvrir()
    {
        await Dossiers.Retrouver();
        fenetres = new(Dispatcher);
        noyau = new(new DisqueWindows(), Path.Combine(ApplicationData.Current.LocalFolder.Path, "reglages.json"),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), fenetres);
        await Web.EnsureCoreWebView2Async();
        var c = Web.CoreWebView2;
        c.Settings.AreDefaultContextMenusEnabled = false;
        c.Settings.AreBrowserAcceleratorKeysEnabled = false;
        c.Settings.IsStatusBarEnabled = false;
        c.Settings.IsZoomControlEnabled = false;
        c.AddWebResourceRequestedFilter(Site + "*", CoreWebView2WebResourceContext.All);
        c.WebResourceRequested += Repondre;
        c.NavigationStarting += (_, e) => e.Cancel = !libre && !e.Uri.StartsWith(Site, StringComparison.Ordinal);
        c.WebMessageReceived += (_, _) => Decouvrir();
        c.NewWindowRequested += (_, e) => e.Handled = true;
        var depot = new Depot(Recevoir);
        CoreDragDropManager.GetForCurrentView().TargetRequested += (_, a) => a.SetTarget(depot);
        Windows.UI.Xaml.Application.Current.EnteredBackground += async (_, e) => { var fin = e.GetDeferral(); try { await Dormir(); } finally { fin.Complete(); } };
        Windows.UI.Xaml.Application.Current.LeavingBackground += async (_, _) => await Reveiller();
        c.Navigate(Site);
        Essai();
    }

    bool reduite;
    int demandes, pauses;
    /// Les morceaux de vidéo déjà servis restaient en mémoire, parfois des centaines de Mo : ils sont rendus trois secondes après la dernière demande.
    readonly System.Threading.Timer menage = new(_ => Ramasser());
    static void Ramasser() => GC.Collect(2, GCCollectionMode.Aggressive, true, true);

    /// Fenêtre réduite, et elle seule : une fenêtre recouverte ou sur un autre écran reste au premier plan pour Windows.
    /// La page rend ses vidéos et ses images quand plus rien ne s'écrit ni ne se charge, puis son moteur est mis en pause.
    async Task Dormir()
    {
        reduite = true;
#if ESSAI
        if (sansRepos) return;
#endif
        var c = Web.CoreWebView2;
        try
        {
            while (Volatile.Read(ref demandes) > 0 || await c.ExecuteScriptAsync("typeof dormir==='function'&&(dort?true:(dormir(),false))") != "true")
            {
                await Task.Delay(100);
                if (!reduite) return;
            }
            Ramasser();
            // le moteur refuse la pause tant que la fenêtre lui paraît visible
            for (int i = 0; reduite && i < 20; i++, await Task.Delay(100))
                try { if (await c.TrySuspendAsync()) { pauses++; return; } } catch (Exception e) when (e is COMException or InvalidOperationException) { }
        }
        catch (Exception e) when (e is COMException or InvalidOperationException) { } // l'écran web se ferme : plus rien à endormir
    }

    async Task Reveiller()
    {
        reduite = false;
        var c = Web.CoreWebView2;
        try
        {
            if (c.IsSuspended) c.Resume();
            await c.ExecuteScriptAsync("typeof reveiller==='function'&&void reveiller()");
        }
        catch (Exception e) when (e is COMException or InvalidOperationException) { }
    }

    partial void Essai();

    async Task Recevoir(StorageFile f)
    {
        await fenetres.Deposer(f);
        _ = Web.CoreWebView2.ExecuteScriptAsync("ouvrir({drop:true})"); // la fenêtre d'où il vient n'attend pas la fin du chargement
    }

    async void Repondre(CoreWebView2 c, CoreWebView2WebResourceRequestedEventArgs a)
    {
        var fin = a.GetDeferral();
        Interlocked.Increment(ref demandes);
        try
        {
            var u = new Uri(a.Request.Uri);
#if ESSAI
            if (PageOuverte(u.AbsolutePath, out var p)) { a.Response = Rendre(c, 200, "Content-Type: text/html; charset=utf-8", p); return; }
#endif
            var d = new Demande(a.Request.Method, Uri.UnescapeDataString(u.AbsolutePath), u.Query,
                a.Request.Headers.Contains("Range") ? a.Request.Headers.GetHeader("Range") : null, await Corps(a.Request.Content));
            var r = await Task.Run(() => noyau.Repondre(d));
            a.Response = Rendre(c, r.Code, "Content-Type: " + r.Type + "\r\nCache-Control: no-store\r\nContent-Security-Policy: " + Consigne
                + (r.Plage == null ? "" : "\r\nAccept-Ranges: bytes\r\nContent-Range: " + r.Plage), r.Corps);
        }
        finally
        {
            fin.Complete();
            Interlocked.Decrement(ref demandes);
            menage.Change(3000, Timeout.Infinite);
        }
    }

    static async Task<byte[]> Corps(IRandomAccessStream? s)
    {
        if (s == null || s.Size == 0) return [];
        var b = new byte[s.Size];
        s.Seek(0);
        using var l = s.AsStreamForRead();
        await l.ReadExactlyAsync(b);
        return b;
    }

    /// L'écran web lit la réponse d'un bloc : elle doit être entière en mémoire, donc rester courte. Elle lui est prêtée, jamais recopiée.
    static CoreWebView2WebResourceResponse Rendre(CoreWebView2 c, int code, string enTetes, byte[] corps) =>
        c.Environment.CreateWebResourceResponse(new MemoryStream(corps, false).AsRandomAccessStream(), code, code < 300 ? "OK" : "Refus", enTetes);
}
