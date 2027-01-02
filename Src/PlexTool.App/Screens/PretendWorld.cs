using PlexTool.App.Services;
using PlexTool.Core;
using PlexTool.Core.Settings;
using PlexTool.Platform;

namespace PlexTool.App.Screens;

/// <summary>
/// What only this app has outside it, as a stand-in, and how the app is put together on a <see cref="Stage"/>.
/// </summary>
internal sealed class PretendWorld
{
    /// <summary>The settings of someone who has filled everything in.</summary>
    public const string SetUp = """
        {
          "version": 1,
          "sshHost": "files.example.com", "sshUsername": "media", "sshPrivateKeyPath": "C:\\Keys\\id_ed25519",
          "remoteMoviesPath": "/srv/media/movies", "remoteShowsPath": "/srv/media/shows", "stagingPath": "/srv/media/downloads",
          "storagePathPrefix": "/srv/media", "plexMountPrefix": "/mnt/media",
          "plexBaseUrl": "http://plex.example.com:32400", "plexMoviesSectionId": "3", "plexShowsSectionId": "7"
        }
        """;

    public PretendServer Server { get; } = new();
    public PretendPlex Plex { get; } = new();

    /// <summary>The secrets as they are before they are encrypted.</summary>
    public ISettingsFile Secrets { get; init; } = new MemorySettingsFile("""{ "SshPassword": null, "SshKeyPassphrase": null, "PlexToken": "pretend-token" }""");

    public AppHost CreateHost(StageSetup setup, Stage stage, TimeProvider time)
    {
        AppParts parts = new(stage.SettingsFile, Secrets, Server, Plex, stage.Log, stage.Updater, stage.Shell, time, setup.Copy == Copy.Installed ? stage.AutoStart : null, setup.Pc);
        return setup.Copy == Copy.Demo ? AppHost.CreateDemo(parts) : new AppHost(setup.Copy, new AppPaths(@"C:\Nowhere"), parts);
    }

    /// <summary>The server answers from another thread, as the real one does. This draws until it has.</summary>
    public static void WaitFor(Stage stage, Func<bool> done)
    {
        DateTime giveUp = DateTime.UtcNow.AddSeconds(20);
        stage.Settle();
        while (!done())
        {
            if (DateTime.UtcNow > giveUp)
                throw new TimeoutException("The pretend server didn't answer.");
            Thread.Sleep(5);
            stage.Settle();
        }
        stage.Settle();
    }
}

/// <summary>A secrets file in memory that, when it can't be read, is set aside under the name the real one gets.</summary>
internal sealed class PretendSecretsFile(string text) : ISettingsFile
{
    public string? Text { get; private set; } = text;

    public string? Read() => Text;

    public void Write(string text) => Text = text;

    public string? SetAside() => "secrets.dat.unreadable-20270101T120000Z";
}
