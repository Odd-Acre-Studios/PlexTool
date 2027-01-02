using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PlexTool.App.ViewModels;

namespace PlexTool.App.Views;

public sealed partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private async void BrowseForKey(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel settings || TopLevel.GetTopLevel(this) is not { } window)
            return;
        IReadOnlyList<IStorageFile> picked = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Pick the file with your private key" });
        if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } file)
            settings.SshPrivateKeyPath = file;
    }

    private async void CopyTokenCommand(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            await clipboard.SetTextAsync(TokenCommand.Text);
    }
}
