using Avalonia.Controls;
using Avalonia.Interactivity;

namespace PlexTool.App.Views;

public sealed partial class RenameView : UserControl
{
    public RenameView() => InitializeComponent();

    private async void BrowseLocalRoot(object? sender, RoutedEventArgs e) => await FolderPicker.Fill(this, "Pick the library to look in");
}
