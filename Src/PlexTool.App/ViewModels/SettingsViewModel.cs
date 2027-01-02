using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlexTool.App.Services;
using PlexTool.Core;
using PlexTool.Core.Naming;
using PlexTool.Core.Settings;

namespace PlexTool.App.ViewModels;

/// <summary>
/// The app's settings. Every change applies and saves at once: the password, passphrase and token to the encrypted file, everything else to
/// settings.json.
/// </summary>
public sealed partial class SettingsViewModel : WorkPageViewModel
{
    private const string GearIcon =
        "M12 9a3 3 0 1 0 0 6a3 3 0 1 0 0-6z M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-2.8 1.17V21a2 2 0 1 1-4 0v-.09"
        + "a1.65 1.65 0 0 0-2.9-1.08l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0-1.17-2.8H3a2 2 0 1 1 0-4h.09a1.65 1.65 0 0 0 1.08-2.9l-.06-.06"
        + "a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 2.8-1.17V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 2.8 1.17l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06"
        + "a1.65 1.65 0 0 0 1.17 2.8H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z";

    /// <summary>What goes to settings.json when it changes, and what goes to the encrypted file.</summary>
    private static readonly HashSet<string?> InSettings =
    [
        nameof(SshHost), nameof(SshPort), nameof(SshUsername), nameof(SshAuthMethod), nameof(SshPrivateKeyPath), nameof(SshHostKeyFingerprint),
        nameof(RemoteMoviesPath), nameof(RemoteShowsPath), nameof(StagingPath), nameof(PlexStorageIsSeparate), nameof(StoragePathPrefix), nameof(PlexMountPrefix),
        nameof(PlexBaseUrl), nameof(SelectedMoviesSection), nameof(SelectedShowsSection), nameof(NamingScheme), nameof(MediaExtensionsText),
        nameof(CleanupMinAgeMinutes), nameof(CleanupPruneParents), nameof(CleanupExclusionsText),
    ];

    private static readonly HashSet<string?> InSecrets = [nameof(SshPassword), nameof(SshKeyPassphrase), nameof(PlexToken)];

    private readonly bool _isFilled;

    public SettingsViewModel(AppHost host, MessagesViewModel messages)
        : base(host, messages, "Settings", GearIcon, "Your server, Plex, names and cleanup, and which version this is. Ctrl+, opens it too.")
    {
        AppSettings settings = host.Settings.Current;
        SshHost = settings.SshHost;
        SshPort = settings.SshPort;
        SshUsername = settings.SshUsername;
        SshAuthMethod = settings.SshAuthMethod;
        SshPrivateKeyPath = settings.SshPrivateKeyPath;
        SshHostKeyFingerprint = settings.SshHostKeyFingerprint;
        RemoteMoviesPath = settings.RemoteMoviesPath;
        RemoteShowsPath = settings.RemoteShowsPath;
        StagingPath = settings.StagingPath;
        PlexStorageIsSeparate = settings.PlexStorageIsSeparate;
        StoragePathPrefix = settings.StoragePathPrefix;
        PlexMountPrefix = settings.PlexMountPrefix;
        PlexBaseUrl = settings.PlexBaseUrl;
        NamingScheme = settings.NamingScheme;
        MediaExtensionsText = string.Join(", ", settings.MediaExtensions);
        CleanupMinAgeMinutes = settings.CleanupMinAgeMinutes;
        CleanupPruneParents = settings.CleanupPruneParents;
        CleanupExclusionsText = string.Join(Environment.NewLine, settings.CleanupExclusions);
        SshPassword = host.Secrets.Current.SshPassword ?? "";
        SshKeyPassphrase = host.Secrets.Current.SshKeyPassphrase ?? "";
        PlexToken = host.Secrets.Current.PlexToken ?? "";
        ThisApp = new ThisAppViewModel(
            new ThisApp(AppHost.Name, AppHost.Version, host.Copy == Copy.Demo, host.Paths?.Root, host.Paths?.Logs, AppHost.OffersStartWithWindows),
            host.Updates, host.Shell, host.AutoStart, host.Log, messages);
        _isFilled = true;
    }

    /// <summary>The last card.</summary>
    public ThisAppViewModel ThisApp { get; }

    // The server
    [ObservableProperty] public partial string SshHost { get; set; }
    [ObservableProperty] public partial int SshPort { get; set; }
    [ObservableProperty] public partial string SshUsername { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsesPrivateKey), nameof(UsesPassword))]
    public partial SshAuthMethod SshAuthMethod { get; set; }

    [ObservableProperty] public partial string SshPrivateKeyPath { get; set; }
    [ObservableProperty] public partial string SshKeyPassphrase { get; set; }
    [ObservableProperty] public partial string SshPassword { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HostKeyText))]
    [NotifyCanExecuteChangedFor(nameof(ForgetHostKeyCommand))]
    public partial string? SshHostKeyFingerprint { get; private set; }

    public bool UsesPrivateKey => SshAuthMethod == SshAuthMethod.PrivateKey;
    public bool UsesPassword => SshAuthMethod == SshAuthMethod.Password;
    public IReadOnlyList<SshAuthMethod> AuthMethods { get; } = Enum.GetValues<SshAuthMethod>();
    public bool KnowsHostKey => !string.IsNullOrWhiteSpace(SshHostKeyFingerprint);
    public string HostKeyText => KnowsHostKey ? SshHostKeyFingerprint! : "Remembered at the first connection.";

    // Folders on the server
    [ObservableProperty] public partial string RemoteMoviesPath { get; set; }
    [ObservableProperty] public partial string RemoteShowsPath { get; set; }
    [ObservableProperty] public partial string StagingPath { get; set; }

    // Plex
    [ObservableProperty] public partial string PlexBaseUrl { get; set; }
    [ObservableProperty] public partial string PlexToken { get; set; }
    [ObservableProperty] public partial PlexSection? SelectedMoviesSection { get; set; }
    [ObservableProperty] public partial PlexSection? SelectedShowsSection { get; set; }
    [ObservableProperty] public partial bool PlexStorageIsSeparate { get; set; }
    [ObservableProperty] public partial string StoragePathPrefix { get; set; }
    [ObservableProperty] public partial string PlexMountPrefix { get; set; }

    public ObservableCollection<PlexSection> PlexSections { get; } = [];
    public bool HasSections => PlexSections.Count > 0;
    public string MoviesSectionHint => SectionHint(Host.Settings.Current.PlexMoviesSectionId);
    public string ShowsSectionHint => SectionHint(Host.Settings.Current.PlexShowsSectionId);

    // Names
    [ObservableProperty] public partial NamingScheme NamingScheme { get; set; }
    [ObservableProperty] public partial string MediaExtensionsText { get; set; }
    public IReadOnlyList<NamingScheme> NamingSchemes { get; } = Enum.GetValues<NamingScheme>();

    // Cleanup
    [ObservableProperty] public partial int CleanupMinAgeMinutes { get; set; }
    [ObservableProperty] public partial bool CleanupPruneParents { get; set; }
    [ObservableProperty] public partial string CleanupExclusionsText { get; set; }

    /// <summary>Shows the password, passphrase and token instead of dots. Never saved.</summary>
    [ObservableProperty] public partial bool ShowSecrets { get; set; }

    [ObservableProperty] public partial bool ShowsTokenHelp { get; private set; }

    /// <summary>Which card is busy, so that only that one says so.</summary>
    [ObservableProperty] public partial bool IsPlexBusy { get; private set; }

    [ObservableProperty] public partial bool IsServerBusy { get; private set; }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (!_isFilled)
            return;
        if (InSettings.Contains(e.PropertyName))
            Host.Settings.Change(Filled);
        else if (InSecrets.Contains(e.PropertyName))
            Host.Secrets.Change(secrets => secrets with { SshPassword = NullIfBlank(SshPassword), SshKeyPassphrase = NullIfBlank(SshKeyPassphrase), PlexToken = NullIfBlank(PlexToken) });
    }

    /// <summary>The settings with what this page shows. The rest, such as the window's place, stays as it is.</summary>
    private AppSettings Filled(AppSettings settings) => settings with
    {
        SshHost = SshHost.Trim(),
        SshPort = SshPort,
        SshUsername = SshUsername.Trim(),
        SshAuthMethod = SshAuthMethod,
        SshPrivateKeyPath = SshPrivateKeyPath.Trim(),
        SshHostKeyFingerprint = KnowsHostKey ? SshHostKeyFingerprint : null,
        RemoteMoviesPath = RemoteMoviesPath.Trim(),
        RemoteShowsPath = RemoteShowsPath.Trim(),
        StagingPath = StagingPath.Trim(),
        PlexStorageIsSeparate = PlexStorageIsSeparate,
        StoragePathPrefix = StoragePathPrefix.Trim(),
        PlexMountPrefix = PlexMountPrefix.Trim(),
        PlexBaseUrl = PlexBaseUrl.Trim(),
        // Nothing is chosen until the libraries are loaded, and then the saved ones still count.
        PlexMoviesSectionId = SelectedMoviesSection?.Key ?? settings.PlexMoviesSectionId,
        PlexShowsSectionId = SelectedShowsSection?.Key ?? settings.PlexShowsSectionId,
        NamingScheme = NamingScheme,
        MediaExtensions = Same(settings.MediaExtensions, Extensions(MediaExtensionsText)),
        CleanupMinAgeMinutes = CleanupMinAgeMinutes,
        CleanupPruneParents = CleanupPruneParents,
        CleanupExclusions = Same(settings.CleanupExclusions, CleanupExclusionsText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)),
    };

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task TestServer()
    {
        IsServerBusy = true;
        await WhileBusy("Connecting to the server...", async () =>
        {
            SshTestResult result = await Host.Server.TestAsync(Host.Settings.Current, Host.Secrets.Current);
            // Trusted from the first connection on. A server that later shows another key is refused.
            if (result.Ok && !KnowsHostKey)
                SshHostKeyFingerprint = result.LearnedFingerprint;
            Tell(result.Ok, result.Message);
        });
        IsServerBusy = false;
    }

    [RelayCommand(CanExecute = nameof(KnowsHostKey))]
    private void ForgetHostKey()
    {
        SshHostKeyFingerprint = null;
        Messages.Success("The server's key is forgotten. The next connection trusts the key it gets then.");
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task LoadLibraries()
    {
        IsPlexBusy = true;
        await WhileBusy("Connecting to Plex...", async () =>
        {
            AppSettings settings = Host.Settings.Current;
            PlexResult result = await Host.Plex.GetSectionsAsync(settings.PlexBaseUrl, Host.Secrets.Current.PlexToken);
            if (result.Ok)
            {
                PlexSections.Clear();
                foreach (PlexSection section in result.Sections)
                    PlexSections.Add(section);
                SelectedMoviesSection = Saved(settings.PlexMoviesSectionId) ?? PlexSections.FirstOrDefault(section => section.Type == "movie");
                SelectedShowsSection = Saved(settings.PlexShowsSectionId) ?? PlexSections.FirstOrDefault(section => section.Type == "show");
                OnPropertyChanged(nameof(HasSections));
            }
            Tell(result.Ok, result.Message);
        });
        IsPlexBusy = false;

        PlexSection? Saved(string? key) => PlexSections.FirstOrDefault(section => section.Key == key);
    }

    [RelayCommand]
    private void ToggleTokenHelp() => ShowsTokenHelp = !ShowsTokenHelp;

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
        TestServerCommand.NotifyCanExecuteChanged();
        LoadLibrariesCommand.NotifyCanExecuteChanged();
    }

    private static string SectionHint(string? key) => key is null ? "Load the libraries first" : $"Library {key}";

    /// <summary>The list that was there if it says the same, so that it doesn't count as a change.</summary>
    private static IReadOnlyList<string> Same(IReadOnlyList<string> before, IReadOnlyList<string> now) => before.SequenceEqual(now) ? before : now;

    private static string? NullIfBlank(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static List<string> Extensions(string text) =>
    [
        .. text.Split([',', ';', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(extension => "." + extension.TrimStart('.').ToLowerInvariant())
            .Where(extension => extension.Length > 1)
            .Distinct(),
    ];
}
