using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlexTool.App.Services;
using PlexTool.Core;
using PlexTool.Core.Naming;
using PlexTool.Core.Settings;

namespace PlexTool.App.ViewModels;

/// <summary>
/// Backs the Settings tab: SSH connection, remote library paths, Plex connection, local staging,
/// naming, and cleanup defaults. Secrets (SSH password / key passphrase, Plex token) are edited
/// here and saved to the DPAPI-encrypted store; everything else goes to settings.json. The Save
/// button is the single commit point - typing does not persist until Save is pressed.
/// </summary>
public sealed partial class SettingsViewModel : PageViewModel
{
    private const string GearIcon =
        "M12 9a3 3 0 1 0 0 6a3 3 0 1 0 0-6z M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-2.8 1.17V21a2 2 0 1 1-4 0v-.09"
        + "a1.65 1.65 0 0 0-2.9-1.08l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0-1.17-2.8H3a2 2 0 1 1 0-4h.09a1.65 1.65 0 0 0 1.08-2.9l-.06-.06"
        + "a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 2.8-1.17V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 2.8 1.17l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06"
        + "a1.65 1.65 0 0 0 1.17 2.8H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z";

    private readonly AppHost _host;

    public SettingsViewModel(AppHost host)
        : base("Settings", GearIcon, "The server, Plex, naming and cleanup. Ctrl+, opens it too.")
    {
        _host = host;
        LoadFrom(host.Settings.Current, host.Secrets.Current);
    }

    // ---- SSH ----
    [ObservableProperty] private string _sshHost = "";
    [ObservableProperty] private int _sshPort = 22;
    [ObservableProperty] private string _sshUsername = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsesPrivateKey))]
    [NotifyPropertyChangedFor(nameof(UsesPassword))]
    private SshAuthMethod _sshAuthMethod = SshAuthMethod.PrivateKey;

    [ObservableProperty] private string _sshPrivateKeyPath = "";
    [ObservableProperty] private string _sshKeyPassphrase = "";
    [ObservableProperty] private string _sshPassword = "";
    [ObservableProperty] private string? _sshHostKeyFingerprint;
    [ObservableProperty] private string _sshStatus = "";
    [ObservableProperty] private bool _isSshBusy;

    public bool UsesPrivateKey => SshAuthMethod == SshAuthMethod.PrivateKey;
    public bool UsesPassword => SshAuthMethod == SshAuthMethod.Password;
    public IReadOnlyList<SshAuthMethod> AuthMethods { get; } = Enum.GetValues<SshAuthMethod>();

    // ---- Media library paths (on the storage box) ----
    [ObservableProperty] private string _remoteMoviesPath = "";
    [ObservableProperty] private string _remoteShowsPath = "";

    // ---- Topology: split (Plex separate from storage) vs unified ----
    [ObservableProperty] private bool _plexStorageIsSeparate = true;
    [ObservableProperty] private string _storagePathPrefix = "";
    [ObservableProperty] private string _plexMountPrefix = "";

    // ---- Plex ----
    [ObservableProperty] private string _plexBaseUrl = "";
    [ObservableProperty] private string _plexToken = "";
    [ObservableProperty] private PlexSection? _selectedMoviesSection;
    [ObservableProperty] private PlexSection? _selectedShowsSection;
    [ObservableProperty] private string _plexStatus = "";
    [ObservableProperty] private bool _isPlexBusy;
    public ObservableCollection<PlexSection> PlexSections { get; } = [];

    // ---- Staging (a folder on the storage box) ----
    [ObservableProperty] private string _stagingPath = "";

    // ---- Naming ----
    [ObservableProperty] private NamingScheme _namingScheme = NamingScheme.PlexRecommended;
    public IReadOnlyList<NamingScheme> NamingSchemes { get; } = Enum.GetValues<NamingScheme>();

    // ---- Cleanup defaults ----
    [ObservableProperty] private int _cleanupMinAgeMinutes = 2;
    [ObservableProperty] private bool _cleanupPruneParents = true;
    [ObservableProperty] private string _cleanupExclusionsText = "";
    [ObservableProperty] private string _mediaExtensionsText = "";

    // ---- Save ----
    [ObservableProperty] private string _saveStatus = "";

    /// <summary>When true, secret fields reveal their text instead of showing dots.</summary>
    [ObservableProperty] private bool _showSecrets;

    [RelayCommand]
    private async Task TestSshAsync()
    {
        IsSshBusy = true;
        SshStatus = "Connecting...";
        try
        {
            (AppSettings settings, Secrets secrets) = BuildConfig();
            SshTestResult result = await _host.Server.TestAsync(settings, secrets);

            // On a first-ever connect, adopt the learned host key so it is persisted (TOFU).
            if (result.Ok && result.LearnedFingerprint is not null
                && string.IsNullOrWhiteSpace(SshHostKeyFingerprint))
            {
                SshHostKeyFingerprint = result.LearnedFingerprint;
            }

            // Auto-save on a successful connection so the entered values (and the learned host key)
            // survive a restart even if the user never clicks Save.
            if (result.Ok)
            {
                Persist();
                SshStatus = result.Message + " Settings saved.";
            }
            else
            {
                SshStatus = result.Message;
            }
        }
        finally
        {
            IsSshBusy = false;
        }
    }

    /// <summary>Forgets the trusted host key so the next connect re-trusts (use only if the server legitimately changed).</summary>
    [RelayCommand]
    private void ClearHostKey()
    {
        SshHostKeyFingerprint = null;
        SshStatus = "Trusted host key cleared - the next test will trust on first use again.";
    }

    [RelayCommand]
    private async Task LoadPlexSectionsAsync()
    {
        IsPlexBusy = true;
        PlexStatus = "Contacting Plex...";
        try
        {
            PlexResult result = await _host.Plex.GetSectionsAsync(PlexBaseUrl, NullIfBlank(PlexToken));

            PlexSections.Clear();
            foreach (PlexSection section in result.Sections)
                PlexSections.Add(section);

            // Re-select whatever was previously mapped, matching by section key.
            SelectedMoviesSection = Find(_host.Settings.Current.PlexMoviesSectionId);
            SelectedShowsSection = Find(_host.Settings.Current.PlexShowsSectionId);

            // Best-effort auto-map by type when nothing is selected yet.
            SelectedMoviesSection ??= PlexSections.FirstOrDefault(s => s.Type == "movie");
            SelectedShowsSection ??= PlexSections.FirstOrDefault(s => s.Type == "show");

            // Auto-save on a successful load so the Plex config + mapping survive a restart.
            if (result.Ok)
            {
                Persist();
                PlexStatus = result.Message + " Settings saved.";
            }
            else
            {
                PlexStatus = result.Message;
            }
        }
        finally
        {
            IsPlexBusy = false;
        }

        PlexSection? Find(string? key) =>
            key is null ? null : PlexSections.FirstOrDefault(s => s.Key == key);
    }

    [RelayCommand]
    private void Save()
    {
        Persist();
        SaveStatus = _host.Settings.Problem is { KeptAs: null } || _host.Secrets.Problem is { KeptAs: null }
            ? "Used for now, but not saved: the old file couldn't be read or renamed. Start PlexTool again to save."
            : $"Saved at {DateTimeOffset.Now:HH:mm:ss}. Secrets are DPAPI-encrypted; settings are in settings.json.";
    }

    /// <summary>Commits the current form to the settings + secret stores. Used by Save and by the auto-save on a successful test.</summary>
    private void Persist()
    {
        (AppSettings settings, Secrets secrets) = BuildConfig();
        _host.Settings.Change(_ => settings);
        _host.Secrets.Change(_ => secrets);
        // Now and not in a moment: the text beside the button says that it is saved.
        _host.Settings.Flush();
        _host.Secrets.Flush();
    }

    /// <summary>Reads the current form state into a settings + secrets pair.</summary>
    private (AppSettings, Secrets) BuildConfig()
    {
        // What this page doesn't edit, such as the window's place, stays as it is.
        AppSettings settings = _host.Settings.Current with
        {
            SshHost = SshHost.Trim(),
            SshPort = SshPort,
            SshUsername = SshUsername.Trim(),
            SshAuthMethod = SshAuthMethod,
            SshPrivateKeyPath = SshPrivateKeyPath.Trim(),
            SshHostKeyFingerprint = string.IsNullOrWhiteSpace(SshHostKeyFingerprint) ? null : SshHostKeyFingerprint,
            RemoteMoviesPath = RemoteMoviesPath.Trim(),
            RemoteShowsPath = RemoteShowsPath.Trim(),
            PlexStorageIsSeparate = PlexStorageIsSeparate,
            StoragePathPrefix = StoragePathPrefix.Trim(),
            PlexMountPrefix = PlexMountPrefix.Trim(),
            PlexBaseUrl = PlexBaseUrl.Trim(),
            // Preserve a previously-saved mapping if the libraries have not been (re)loaded this session.
            PlexMoviesSectionId = SelectedMoviesSection?.Key ?? _host.Settings.Current.PlexMoviesSectionId,
            PlexShowsSectionId = SelectedShowsSection?.Key ?? _host.Settings.Current.PlexShowsSectionId,
            StagingPath = StagingPath.Trim(),
            NamingScheme = NamingScheme,
            CleanupMinAgeMinutes = CleanupMinAgeMinutes,
            CleanupPruneParents = CleanupPruneParents,
            CleanupExclusions = SplitLines(CleanupExclusionsText),
            MediaExtensions = NormalizeExtensions(MediaExtensionsText),
        };

        Secrets secrets = new Secrets
        {
            SshPassword = NullIfBlank(SshPassword),
            SshKeyPassphrase = NullIfBlank(SshKeyPassphrase),
            PlexToken = NullIfBlank(PlexToken),
        };

        return (settings, secrets);
    }

    private void LoadFrom(AppSettings s, Secrets sec)
    {
        SshHost = s.SshHost;
        SshPort = s.SshPort;
        SshUsername = s.SshUsername;
        SshAuthMethod = s.SshAuthMethod;
        SshPrivateKeyPath = s.SshPrivateKeyPath;
        SshHostKeyFingerprint = s.SshHostKeyFingerprint;
        RemoteMoviesPath = s.RemoteMoviesPath;
        RemoteShowsPath = s.RemoteShowsPath;
        PlexStorageIsSeparate = s.PlexStorageIsSeparate;
        StoragePathPrefix = s.StoragePathPrefix;
        PlexMountPrefix = s.PlexMountPrefix;
        PlexBaseUrl = s.PlexBaseUrl;
        StagingPath = s.StagingPath;
        NamingScheme = s.NamingScheme;
        CleanupMinAgeMinutes = s.CleanupMinAgeMinutes;
        CleanupPruneParents = s.CleanupPruneParents;
        CleanupExclusionsText = string.Join(Environment.NewLine, s.CleanupExclusions);
        MediaExtensionsText = string.Join(", ", s.MediaExtensions);

        SshPassword = sec.SshPassword ?? "";
        SshKeyPassphrase = sec.SshKeyPassphrase ?? "";
        PlexToken = sec.PlexToken ?? "";
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static IReadOnlyList<string> SplitLines(string text) =>
        text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static IReadOnlyList<string> NormalizeExtensions(string text)
    {
        return text
            .Split([',', ';', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(e => e.StartsWith('.') ? e.ToLowerInvariant() : "." + e.ToLowerInvariant())
            .Distinct()
            .ToList();
    }
}
