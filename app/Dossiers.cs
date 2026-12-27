using Windows.Storage;
using Windows.Storage.AccessCache;
using Windows.Storage.Pickers;
using Windows.System;
using Windows.UI.Core;

namespace Annoter;

/// Les dossiers que la personne a donnés à l'app, dans la fenêtre de Windows. Windows les retient d'une fois sur l'autre.
static class Dossiers
{
    static StorageItemAccessList Donnes => StorageApplicationPermissions.FutureAccessList;

    public static async Task<string?> Choisir()
    {
        var p = new FolderPicker { SuggestedStartLocation = PickerLocationId.Downloads };
        p.FileTypeFilter.Add("*");
        var f = await p.PickSingleFolderAsync();
        if (f == null) return null;
        if (!Donnes.Entries.Any(e => e.Metadata == f.Path)) Donnes.Add(f, f.Path);
        return f.Path;
    }

    /// Redemande à Windows les dossiers déjà donnés : sans cela, leurs chemins restent fermés après un redémarrage.
    public static async Task Retrouver()
    {
        foreach (var e in Donnes.Entries.ToList())
            try { await Donnes.GetFolderAsync(e.Token); }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException or ArgumentException) { } // disque débranché ou dossier supprimé
    }

    /// Rend à Windows les dossiers qui ne contiennent aucun de ceux dont l'app se sert encore.
    public static void Garder(IReadOnlyList<string> utiles)
    {
        foreach (var e in Donnes.Entries.ToList())
            if (!utiles.Any(u => (Path.TrimEndingDirectorySeparator(u) + "\\").StartsWith(Path.TrimEndingDirectorySeparator(e.Metadata) + "\\", StringComparison.OrdinalIgnoreCase))) Donnes.Remove(e.Token);
    }

    /// Vers la Corbeille de Windows, jamais un effacement définitif.
    public static async Task Jeter(string fichier) => await (await StorageFile.GetFileFromPathAsync(fichier)).DeleteAsync(StorageDeleteOption.Default);
}

/// Les fenêtres de Windows. Le noyau travaille à côté de l'écran ; elles, ne s'ouvrent que depuis l'écran.
sealed class Fenetres(CoreDispatcher ecran) : IFenetres
{
    Choisi? depose;

    T Depuis<T>(Func<Task<T>> f)
    {
        var fini = new TaskCompletionSource<T>();
        _ = ecran.RunAsync(CoreDispatcherPriority.Normal, async () =>
        {
            try { fini.SetResult(await f()); } catch (Exception e) { fini.SetException(e); }
        });
        return fini.Task.GetAwaiter().GetResult();
    }

    public string? Dossier() => Depuis(Dossiers.Choisir);

    public Choisi? Fichier() => Depuis(async () =>
    {
        var p = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.Downloads };
        foreach (var e in Genres.Extensions) p.FileTypeFilter.Add(e);
        return await p.PickSingleFileAsync() is { } f ? await Lu(f) : null;
    });

    public async Task Deposer(StorageFile f) => depose = await Lu(f);
    public Choisi? Depose() => depose;

    static async Task<Choisi> Lu(StorageFile f) => new(f.Path, (long)(await f.GetBasicPropertiesAsync()).Size, () =>
    {
        try { return f.OpenStreamForReadAsync().GetAwaiter().GetResult(); }
        catch (Exception e) when (e is not IOException) { throw new IOException(e.Message, e); }
    });

    public void Garder(IReadOnlyList<string> dossiers) => Dossiers.Garder(dossiers);
    public void Montrer(string dossier, IReadOnlyList<string> fichiers)
    {
        if (!Depuis(async () =>
        {
            var o = new FolderLauncherOptions();
            foreach (var f in fichiers) o.ItemsToSelect.Add(await StorageFile.GetFileFromPathAsync(f));
            return await Launcher.LaunchFolderPathAsync(dossier, o);
        })) throw new IOException(Langue.Tr("Windows n'a pas ouvert le dossier ", "Windows did not open the folder ") + dossier);
    }

    public void MontrerCorbeille() => Montrer("shell:RecycleBinFolder", []);
}
