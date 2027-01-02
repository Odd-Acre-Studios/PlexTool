using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlexTool.App.Services;
using PlexTool.Core.Updates;

namespace PlexTool.App.ViewModels;

/// <summary>The window: the rail, and the page that is open.</summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly AppHost _host;

    public MainWindowViewModel(AppHost host)
    {
        _host = host;
        Messages = new MessagesViewModel(host.Time);
        Settings = new SettingsViewModel(host, Messages);
        Tools = new ToolsViewModel(host, Messages);
        Pages = [new ImportPageViewModel(host, Messages), new RenameViewModel(host, Messages), new CleanupViewModel(host, Messages), Tools];
        host.Updates.Changed += _ =>
        {
            OnPropertyChanged(nameof(IsUpdateReady));
            OnPropertyChanged(nameof(VersionText));
            OnPropertyChanged(nameof(VersionTip));
        };
        Page = Pages[0];
        Page.IsOpen = true;

        if (host.Secrets.Problem is { } problem)
            Messages.Warning("Your saved password and Plex token couldn't be read, so the app started without them. " + (problem.KeptAs is null
                ? "The old file is in use by something else, so changes are not saved this time."
                : $"Enter them again in Settings. The old file is kept as {problem.KeptAs}."));
        host.Secrets.SaveFailed += _ => Dispatcher.UIThread.Post(() => Messages.Error("Your password and Plex token couldn't be saved."));
    }

    public string Title => _host.Title;
    public string Name => AppHost.Name;

    /// <summary>The version in the rail turns into the update button once an update is ready.</summary>
    public bool IsUpdateReady => _host.Updates.State.Status == UpdateStatus.Ready;

    public string VersionText => IsUpdateReady ? "Restart and install" : "Version " + AppHost.Version;

    public string VersionTip => IsUpdateReady
        ? $"Version {_host.Updates.State.Version} is ready. The app saves everything, closes, and comes back as the new version. If you leave it, it installs when you quit."
        : "Opens the app's page on GitHub, with its source code and what changed in each version.";

    /// <summary>The rail's pages from the top. Settings sits apart, at the bottom.</summary>
    public IReadOnlyList<PageViewModel> Pages { get; }

    public SettingsViewModel Settings { get; }

    /// <summary>Also behind the window's keys: a scan can be asked for on any page.</summary>
    public ToolsViewModel Tools { get; }

    public MessagesViewModel Messages { get; }

    [ObservableProperty] public partial PageViewModel Page { get; private set; }

    [RelayCommand]
    private void Open(PageViewModel page)
    {
        Page.IsOpen = false;
        Page = page;
        Page.IsOpen = true;
    }

    [RelayCommand]
    private void ClickVersion()
    {
        if (IsUpdateReady)
            _host.Updates.RestartAndInstall();
        else
            _host.Shell.GitHub(AppHost.RepositoryUrl);
    }
}
