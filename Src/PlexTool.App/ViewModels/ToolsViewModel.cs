using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlexTool.App.Services;
using PlexTool.Core;
using PlexTool.Core.Settings;

namespace PlexTool.App.ViewModels;

/// <summary>
/// Small things to do by hand. To add one: a command here, a row in ToolsView and, if it should work on every page, a key in MainWindow.axaml.
/// What came of it goes to the message bar, which is on every page.
/// </summary>
public sealed partial class ToolsViewModel(AppHost host, MessagesViewModel messages)
    : WorkPageViewModel(host, messages, "Tools", Wrench, "Scan a library now, test the connections, and open the app's folder.")
{
    private const string Wrench = "M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94z";

    public bool HasFolder => Host.Paths is not null;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ScanMovies() => Scan("Asking Plex to scan the movies...", settings => settings.PlexMoviesSectionId);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ScanShows() => Scan("Asking Plex to scan the shows...", settings => settings.PlexShowsSectionId);

    private Task Scan(string doing, Func<AppSettings, string?> section) => WhileBusy(doing, async () =>
    {
        AppSettings settings = Host.Settings.Current;
        PlexResult result = await Host.Plex.RefreshAsync(settings.PlexBaseUrl, Host.Secrets.Current.PlexToken, section(settings), scanPath: null);
        Tell(result.Ok, result.Message);
    });

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task TestServer() => WhileBusy("Connecting to the server...", async () =>
    {
        SshTestResult result = await Host.Server.TestAsync(Host.Settings.Current, Host.Secrets.Current);
        Tell(result.Ok, result.Message);
    });

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task TestPlex() => WhileBusy("Connecting to Plex...", async () =>
    {
        PlexResult result = await Host.Plex.GetSectionsAsync(Host.Settings.Current.PlexBaseUrl, Host.Secrets.Current.PlexToken);
        Tell(result.Ok, result.Message);
    });

    /// <summary>The folder with the settings, the encrypted secrets and the log.</summary>
    [RelayCommand(CanExecute = nameof(HasFolder))]
    private void OpenFolder()
    {
        try
        {
            Host.Shell.Folder(Host.Paths!.Root);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception)
        {
            Host.Log.FolderNotOpened(error);
            Messages.Error($"The settings folder couldn't be opened: {error.Message}");
        }
    }

    private void Tell(bool worked, string text)
    {
        Summary = "";
        if (worked)
            Messages.Success(text);
        else
            Messages.Warning(text);
    }

    protected override void CanRunChanged()
    {
        ScanMoviesCommand.NotifyCanExecuteChanged();
        ScanShowsCommand.NotifyCanExecuteChanged();
        TestServerCommand.NotifyCanExecuteChanged();
        TestPlexCommand.NotifyCanExecuteChanged();
    }
}
