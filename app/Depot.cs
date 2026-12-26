using Windows.ApplicationModel.DataTransfer;
using Windows.ApplicationModel.DataTransfer.DragDrop.Core;
using Windows.Foundation;
using Windows.Storage;

namespace Annoter;

/// Reçoit ce qu'on glisse sur la fenêtre. L'écran web n'en reçoit rien dans une app enfermée (vu à l'essai) : l'app répond donc elle-même à Windows.
sealed partial class Depot(Func<StorageFile, Task> recevoir) : ICoreDropOperationTarget
{
    public IAsyncOperation<DataPackageOperation> EnterAsync(CoreDragInfo i, CoreDragUIOverride u) => Accepter(i, u);
    public IAsyncOperation<DataPackageOperation> OverAsync(CoreDragInfo i, CoreDragUIOverride u) => Accepter(i, u);
    public IAsyncAction LeaveAsync(CoreDragInfo i) => Task.CompletedTask.AsAsyncAction();
    public IAsyncOperation<DataPackageOperation> DropAsync(CoreDragInfo i) => Lacher(i).AsAsyncOperation();

    static IAsyncOperation<DataPackageOperation> Accepter(CoreDragInfo i, CoreDragUIOverride u)
    {
        bool oui = i.Data.Contains(StandardDataFormats.StorageItems);
        if (oui) u.Caption = Langue.Tr("Charger dans l'app", "Load into the app");
        return Task.FromResult(oui ? DataPackageOperation.Copy : DataPackageOperation.None).AsAsyncOperation();
    }

    /// L'app ne reçoit que la lecture du fichier : l'original ne bouge pas.
    async Task<DataPackageOperation> Lacher(CoreDragInfo i)
    {
        if (!i.Data.Contains(StandardDataFormats.StorageItems) || (await i.Data.GetStorageItemsAsync()).OfType<StorageFile>().FirstOrDefault() is not { } f) return DataPackageOperation.None;
        await recevoir(f);
        return DataPackageOperation.Copy;
    }
}
