using Avalonia.Controls;
using Avalonia.Interactivity;

namespace PlexTool.App.Views;

public sealed partial class CleanupView : UserControl
{
    public CleanupView() => InitializeComponent();

    private async void BrowseLocalRoot(object? sender, RoutedEventArgs e) => await FolderPicker.Fill(this, "Pick the folder to clean up");
}
