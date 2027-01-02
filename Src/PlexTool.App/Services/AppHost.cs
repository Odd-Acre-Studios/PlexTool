using PlexTool.App.Backends;

namespace PlexTool.App.Services;

/// <summary>
/// Composition root. Owns the persisted configuration (non-secret <see cref="AppSettings"/>
/// plus DPAPI-encrypted <see cref="Secrets"/>), the connection services, and the update poller.
/// ViewModels take an <see cref="AppHost"/> and read/update state through it - they never touch
/// the stores directly.
/// </summary>
public sealed class AppHost : IDisposable
{
    private readonly SettingsStore _settingsStore;
    private readonly SecretStore _secretStore;
    private readonly UpdateService _updates;

    public AppHost() : this(AppPaths.BaseDirectory)
    {
    }

    /// <summary>Tests give a folder of their own, so they never read the user's.</summary>
    public AppHost(string folder)
    {
        _settingsStore = new SettingsStore(Path.Combine(folder, "settings.json"));
        _secretStore = new SecretStore(Path.Combine(folder, "secrets.dat"));

        Settings = _settingsStore.Load();
        Secrets = _secretStore.Load();
        Notice = string.Join("\n", new[]
        {
            _settingsStore.Problem?.Tell("settings", "the standard ones"),
            _secretStore.Problem?.Tell("saved password and Plex token", "none"),
        }.OfType<string>());

        // Built last so it can read Settings.SkippedUpdateVersion and call back into UpdateSettings.
        _updates = new UpdateService(this);
    }

    /// <summary>Connects to the media server over SSH/SFTP (auth wiring + host-key TOFU).</summary>
    public SshService Ssh { get; } = new();

    /// <summary>Talks to the Plex server (list sections now; scan triggers in phase 4).</summary>
    public PlexClient Plex { get; } = new();

    /// <summary>What the user has to know about the saved files; empty when all is well.</summary>
    public string Notice { get; }

    /// <summary>App-wide, non-secret settings. Update via <see cref="UpdateSettings"/>.</summary>
    public AppSettings Settings { get; private set; }

    /// <summary>
    /// The decrypted secrets, held in memory for the app's lifetime. Update via
    /// <see cref="UpdateSecrets"/>. Never bind these directly into logs or error text.
    /// </summary>
    public Secrets Secrets { get; private set; }

    /// <summary>Raised after <see cref="Settings"/> changes - fired on the caller's thread.</summary>
    public event Action<AppSettings>? SettingsChanged;

    /// <summary>Tracks the latest GitHub release and backs the main window's update banner.</summary>
    public UpdateService Updates => _updates;

    /// <summary>Persists new non-secret settings and notifies listeners.</summary>
    public void UpdateSettings(AppSettings settings)
    {
        Settings = settings;
        _settingsStore.Save(settings);
        SettingsChanged?.Invoke(settings);
    }

    /// <summary>Persists new secrets to the DPAPI-encrypted store and updates the in-memory copy.</summary>
    public void UpdateSecrets(Secrets secrets)
    {
        Secrets = secrets;
        if (OperatingSystem.IsWindows())
            _secretStore.Save(secrets);
    }

    public void Dispose() => _updates.Dispose();
}
