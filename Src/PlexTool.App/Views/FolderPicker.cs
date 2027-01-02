using Avalonia.Controls;
using Avalonia.Platform.Storage;
using PlexTool.App.ViewModels;

namespace PlexTool.App.Views;

/// <summary>Windows' own window for picking a folder.</summary>
internal static class FolderPicker
{
    /// <summary>Fills in the folder of a page that works on one. Cancel leaves it as it was.</summary>
    public static async Task Fill(Control view, string title)
    {
        if (view.DataContext is not FolderPageViewModel page || TopLevel.GetTopLevel(view) is not { } window)
            return;
        IReadOnlyList<IStorageFolder> picked = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title });
        if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } folder)
            page.LocalRoot = folder;
    }
}
