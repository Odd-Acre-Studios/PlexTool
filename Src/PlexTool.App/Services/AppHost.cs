using System.Reflection;
using PlexTool.App.Screens;
using PlexTool.Core;
using PlexTool.Core.Diagnostics;
using PlexTool.Core.Settings;
using PlexTool.Core.Updates;
using PlexTool.Core.Windows;
using PlexTool.Platform;

namespace PlexTool.App.Services;

/// <summary>The outside world, as the app sees it. Tests and the demo swap these.</summary>
/// <param name="Secrets">The file with the password, passphrase and token.</param>
/// <param name="AutoStart">Null for a copy that can't start with Windows: only an installed one can.</param>
/// <param name="Pc">This PC's name.</param>
public sealed record AppParts(ISettingsFile Settings, ISettingsFile Secrets, IMediaServer Server, IPlex Plex, IDiagSink Log, IUpdater Updater, IShellOpen Shell,
    TimeProvider Time, IAutoStart? AutoStart = null, string Pc = "");

/// <summary>What the app runs on, wired by hand in one place.</summary>
public sealed class AppHost : IWindowMemory, IUpdateMemory, IDisposable
{
    public const string Name = "PlexTool";

    /// <summary>Given to Windows when encrypting. Files of every version so far were written with it, so it never changes.</summary>
    public const string SecretsPurpose = "PlexTool.Secrets.v1";

    private readonly IDiagSink _sink;
    private readonly string _pc;

    public AppHost(Copy copy, AppPaths? paths, AppParts parts)
    {
        Copy = copy;
        Paths = paths;
        Server = parts.Server;
        Plex = parts.Plex;
        Shell = parts.Shell;
        AutoStart = parts.AutoStart;
        Time = parts.Time;
        _pc = parts.Pc;
        _sink = parts.Log;
        Log = new DiagLog(parts.Log);
        Log.AppStarted(Version, copy.ToString().ToLowerInvariant());
        Settings = new SettingsKeeper<AppSettings>(parts.Settings, parts.Time);
        if (Settings.Problem is { } problem)
            Log.SettingsUnreadable(problem.Reason, problem.KeptAs);
        Settings.SaveFailed += Log.SettingsNotSaved;
        Secrets = new SettingsKeeper<Secrets>(parts.Secrets, parts.Time);
        if (Secrets.Problem is { } secretsProblem)
            Log.SecretsUnreadable(secretsProblem.KeptAs);
        Secrets.SaveFailed += _ => Log.SecretsNotSaved();
        Updates = new UpdateService(parts.Updater, parts.Time, Log, this);
    }

    public static string Version { get; } =
        typeof(AppHost).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    /// <summary>The app's GitHub page, from Directory.Build.props.</summary>
    public static string RepositoryUrl { get; } = Chosen("AppRepositoryUrl");

    /// <summary>Whether this app has the Start with Windows option at all, from Directory.Build.props.</summary>
    public static bool OffersStartWithWindows { get; } = Chosen("AppStartWithWindows") == "true";

    public Copy Copy { get; }

    /// <summary>Null in the demo, which keeps nothing.</summary>
    public AppPaths? Paths { get; }

    public IMediaServer Server { get; }
    public IPlex Plex { get; }
    public IShellOpen Shell { get; }
    public IAutoStart? AutoStart { get; }
    public TimeProvider Time { get; }
    public DiagLog Log { get; }
    public SettingsKeeper<AppSettings> Settings { get; }

    /// <summary>Never put these in a message, a log line or an error.</summary>
    public SettingsKeeper<Secrets> Secrets { get; }

    public UpdateService Updates { get; }

    public string Title => Copy switch
    {
        Copy.Dev => Name + " (dev)",
        Copy.Demo => Name + " (demo)",
        _ => Name,
    };

    WindowPlacement? IWindowMemory.Window
    {
        get => Copy == Copy.Portable ? PcWindows.On(Settings.Current.WindowOnPcs, _pc) : Settings.Current.Window;
        set => Settings.Change(settings => Copy == Copy.Portable && value is not null
            ? settings with { WindowOnPcs = PcWindows.With(settings.WindowOnPcs, _pc, value) }
            : settings with { Window = value });
    }

    string? IUpdateMemory.SkippedUpdate
    {
        get => Settings.Current.SkippedUpdateVersion;
        set => Settings.Change(settings => settings with { SkippedUpdateVersion = value });
    }

    /// <summary>The user's app, with its data in the given folders.</summary>
    /// <param name="earlierFolder">Where versions up to 0.1.3 kept everything, for every kind of copy.</param>
    public static AppHost CreateReal(Copy copy, AppPaths paths, IUpdater updater, string earlierFolder, IAutoStart? autoStart = null)
    {
        string secretsPath = Path.Combine(paths.Root, ProtectedFile.NameFor(copy, Environment.MachineName, Environment.UserName));
        ISettingsFile settings = new SettingsFile(paths.Settings, TimeProvider.System);
        ISettingsFile secrets = new ProtectedFile(secretsPath, SecretsPurpose, TimeProvider.System);
        try
        {
            EarlierData.BringAlong(copy, (Path.Combine(earlierFolder, "secrets.dat"), secretsPath), (Path.Combine(earlierFolder, "settings.json"), paths.Settings));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            settings = new HeldBackFile(error);
            secrets = new HeldBackFile(error);
        }
        return new AppHost(copy, paths, new AppParts(settings, secrets, new SshService(), new PlexClient(),
            new LogFile(Path.Combine(paths.Logs, Name.ToLowerInvariant() + ".log"), TimeProvider.System),
            updater, new ShellOpen(), TimeProvider.System, autoStart, Environment.MachineName));
    }

    /// <summary>Made-up data that touches nothing real.</summary>
    public static AppHost CreateDemo(AppParts? parts = null) => new(Copy.Demo, null, parts ?? new AppParts(
        new MemorySettingsFile(PretendWorld.SetUp), new MemorySettingsFile(), new PretendServer(), new PretendPlex(),
        new NoDiagSink(), new NoUpdater(), new ShellOpen(), TimeProvider.System));

    private static string Chosen(string name) =>
        typeof(AppHost).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(data => data.Key == name).Value ?? "";

    /// <summary>Saves what is left, then lets a downloaded update install.</summary>
    public void Dispose()
    {
        Settings.Dispose();
        Secrets.Dispose();
        Updates.OnQuit();
        Updates.Dispose();
        Log.AppStopped();
        (_sink as IDisposable)?.Dispose();
    }
}
