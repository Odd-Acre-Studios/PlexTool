using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlexTool.App.Services;
using PlexTool.Core;

namespace PlexTool.App.ViewModels;

/// <summary>
/// Home for quick one-off utility actions (manual Plex scans, connection tests, open config folder).
/// Surfaced as the Tools tab and bound to window keybindings. To add a utility: write a
/// <c>[RelayCommand]</c> method here, add a button in ToolsView, and optionally a KeyBinding in
/// MainWindow.axaml. Keep each action self-contained and set <see cref="Result"/> with the outcome.
/// </summary>
public sealed partial class ToolsViewModel : PageViewModel
{
    private const string Wrench = "M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94z";

    private readonly AppHost _host;
    private readonly MessagesViewModel _messages;

    public ToolsViewModel(AppHost host, MessagesViewModel messages)
        : base("Tools", Wrench, "Scan a library now, test the connections, and open the app's folder.")
    {
        _host = host;
        _messages = messages;
    }

    /// <summary>Last action's outcome, shown in the Tools tab.</summary>
    [ObservableProperty] private string _result = "";

    [ObservableProperty] private bool _isBusy;

    /// <summary>Trigger a full scan of the Movies library (Ctrl+M).</summary>
    [RelayCommand]
    private Task ScanMovies() => ScanAsync(MediaKind.Movie);

    /// <summary>Trigger a full scan of the TV Shows library (Ctrl+T).</summary>
    [RelayCommand]
    private Task ScanShows() => ScanAsync(MediaKind.Show);

    private async Task ScanAsync(MediaKind kind)
    {
        if (IsBusy)
            return;
        IsBusy = true;
        Result = $"Requesting {(kind == MediaKind.Movie ? "Movies" : "Shows")} scan...";
        try
        {
            string? sectionId = kind == MediaKind.Movie
                ? _host.Settings.Current.PlexMoviesSectionId
                : _host.Settings.Current.PlexShowsSectionId;

            // No path -> full-section refresh.
            PlexResult result = await _host.Plex.RefreshAsync(
                _host.Settings.Current.PlexBaseUrl, _host.Secrets.Current.PlexToken, sectionId, scanPath: null);
            Result = result.Message;
            // The keys work on every page, and only the message bar is on all of them.
            if (result.Ok)
                _messages.Success(result.Message);
            else
                _messages.Warning(result.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Verify the SSH connection to the storage box.</summary>
    [RelayCommand]
    private async Task TestSsh()
    {
        if (IsBusy)
            return;
        IsBusy = true;
        Result = "Testing SSH...";
        try
        {
            SshTestResult result = await _host.Server.TestAsync(_host.Settings.Current, _host.Secrets.Current);
            Result = result.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Verify Plex and report how many libraries it sees.</summary>
    [RelayCommand]
    private async Task TestPlex()
    {
        if (IsBusy)
            return;
        IsBusy = true;
        Result = "Testing Plex...";
        try
        {
            PlexResult result = await _host.Plex.GetSectionsAsync(_host.Settings.Current.PlexBaseUrl, _host.Secrets.Current.PlexToken);
            Result = result.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Opens the folder with the settings, the encrypted secrets and the log.</summary>
    [RelayCommand]
    private void OpenConfigFolder()
    {
        if (_host.Paths is not { } paths)
        {
            Result = "The demo keeps nothing, so it has no folder.";
            return;
        }
        try
        {
            _host.Shell.Folder(paths.Root);
            Result = $"Opened {paths.Root}";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception)
        {
            _host.Log.FolderNotOpened(error);
            Result = "Could not open the config folder: " + error.Message;
        }
    }
}
