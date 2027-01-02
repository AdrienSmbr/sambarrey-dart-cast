using SambarreyDart.Ui.Services;

namespace SambarreyDart.App.Services;

/// <summary>Export par la feuille de partage du système, import par son sélecteur de fichiers.</summary>
internal sealed class DeviceFileExchange : IFileExchange
{
    public async Task<bool> ShareAsync(string fileName, Func<Stream, Task> write)
    {
        var path = Path.Combine(FileSystem.CacheDirectory, fileName);
        await using (var stream = File.Create(path))
        {
            await write(stream);
        }

        await MainThread.InvokeOnMainThreadAsync(() => Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Sauvegarde Sambarrey Dart",
            File = new ShareFile(path),
            // Sur iPad, la feuille de partage s'ancre à un point : le centre de l'écran.
            PresentationSourceBounds = new Rect(512, 384, 1, 1),
        }));
        return true;
    }

    public async Task<PickedFile?> PickAsync()
    {
        var picked = await MainThread.InvokeOnMainThreadAsync(() => FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Choisir une sauvegarde",
            FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                [DevicePlatform.iOS] = ["public.data", "public.content"],
                [DevicePlatform.Android] = ["*/*"],
            }),
        }));
        if (picked is null) return null;

        // Le fichier choisi peut disparaître dès que le sélecteur se ferme : on travaille sur une copie.
        var copy = Path.Combine(FileSystem.CacheDirectory, "import-" + Path.GetFileName(picked.FileName));
        await using var source = await picked.OpenReadAsync();
        await using var target = File.Create(copy);
        await source.CopyToAsync(target);
        return new PickedFile(picked.FileName, copy);
    }
}
