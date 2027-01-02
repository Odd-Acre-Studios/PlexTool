using System.Windows.Input;
using Avalonia.Controls;
using PlexTool.App.Services;
using PlexTool.App.ViewModels;
using PlexTool.Core;
using PlexTool.Core.Settings;

namespace PlexTool.App.Screens;

/// <summary>One screen in one state, to draw and look at.</summary>
/// <param name="Name">Also the picture's file name.</param>
internal sealed record ScreenState(string Name, StageSetup Setup, Action<Stage>? Arrange = null)
{
    private static readonly StageSetup New = new();
    private static readonly StageSetup InUse = new(Settings: PretendWorld.SetUp);
    private static readonly StageSetup Smallest = InUse with { Width = 900, Height = 560 };
    private static readonly StageSetup Wide = InUse with { Width = 2560, Height = 1080 };

    /// <summary>Every screen in every state it can be in. A new screen or state is added here; the tests then check it too.</summary>
    public static IReadOnlyList<ScreenState> All { get; } =
    [
        // Import
        new("import-first-run", New),
        new("import-not-loaded", InUse),
        new("import-loading", InUse, stage =>
        {
            stage.World.Server.Gate = new TaskCompletionSource();
            Import(stage).LoadCommand.Execute(null);
        }),
        new("import-loaded", InUse, Load),
        new("import-staging-empty", InUse, stage =>
        {
            foreach (string file in stage.World.Server.Files.All.Where(file => file.StartsWith("/srv/media/downloads/", StringComparison.Ordinal)))
                stage.World.Server.Files.Delete(file);
            foreach (MediaEntry folder in stage.World.Server.Files.List("/srv/media/downloads"))
                stage.World.Server.Files.Delete(folder.FullPath);
            Load(stage);
        }),
        new("import-movie-picked", InUse, stage => PickMovie(stage)),
        new("import-movie-preview", InUse, stage =>
        {
            PickMovie(stage);
            Run(stage, preview: true);
        }),
        new("import-show-preview", InUse, stage =>
        {
            PickShow(stage);
            Run(stage, preview: true);
        }),
        new("import-movie-done", InUse, stage =>
        {
            PickMovie(stage);
            Run(stage, preview: false);
        }),
        new("import-show-partly-done", InUse, stage =>
        {
            stage.World.Server.Files.Stuck = "/srv/media/downloads/Harbor.Lights.S01/Harbor.Lights.S01E03.mkv";
            PickShow(stage);
            Run(stage, preview: false);
        }),
        new("import-no-connection", InUse, stage =>
        {
            stage.World.Server.Failure = new IOException("No connection could be made because the server didn't answer.");
            Load(stage, succeeds: false);
        }),
        new("import-long-names", InUse, stage => LongNames(stage)),

        // Rename
        new("rename-first-run", New, stage => Open(stage, stage.Model.Pages[1])),
        new("rename", InUse, stage => Open(stage, stage.Model.Pages[1])),
        new("rename-this-pc", InUse, stage => { Open(stage, Rename(stage)); Rename(stage).ChooseTargetCommand.Execute(OperationTarget.Local); Rename(stage).LocalRoot = @"D:\Media\Movies"; }),
        new("rename-loading", InUse, stage =>
        {
            stage.World.Server.Gate = new TaskCompletionSource();
            Open(stage, Rename(stage));
            Rename(stage).PreviewCommand.Execute(null);
        }),
        new("rename-preview", InUse, stage => PreviewShows(stage)),
        new("rename-nothing-picked", InUse, stage =>
        {
            PreviewShows(stage);
            Rename(stage).PickNoneCommand.Execute(null);
        }),
        new("rename-partly-done", InUse, stage =>
        {
            PreviewShows(stage);
            stage.World.Server.Files.Stuck = "/srv/media/shows/Harbor Lights/Season 01/harbor.lights.s01e04.mkv";
            Do(stage, Rename(stage), Rename(stage).RenameCommand);
        }),
        new("rename-library-empty", InUse, stage =>
        {
            stage.World.Server.Files.Delete("/srv/media/movies/Quiet River (2016)/Quiet River (2016).mkv");
            Open(stage, Rename(stage));
            Do(stage, Rename(stage), Rename(stage).PreviewCommand);
        }),
        new("rename-no-connection", InUse, stage =>
        {
            stage.World.Server.Failure = new IOException("No connection could be made because the server didn't answer.");
            Open(stage, Rename(stage));
            Do(stage, Rename(stage), Rename(stage).PreviewCommand);
        }),

        // Cleanup
        new("cleanup-first-run", New, stage => Open(stage, stage.Model.Pages[2])),
        new("cleanup", InUse, stage => Open(stage, stage.Model.Pages[2])),
        new("cleanup-other-folder", InUse, stage => { Open(stage, Cleanup(stage)); Cleanup(stage).ChooseCommand.Execute(CleanupFolder.Custom); }),
        new("cleanup-this-pc", InUse, stage => { Open(stage, Cleanup(stage)); Cleanup(stage).ChooseTargetCommand.Execute(OperationTarget.Local); }),
        new("cleanup-preview", InUse, stage => PreviewCleanup(stage)),
        new("cleanup-done", InUse, stage =>
        {
            PreviewCleanup(stage);
            Do(stage, Cleanup(stage), Cleanup(stage).DeleteCommand);
        }),
        new("cleanup-partly-done", InUse, stage =>
        {
            PreviewCleanup(stage);
            stage.World.Server.Files.Stuck = "/srv/media/downloads/Old.Show.S02/Extras";
            stage.World.Server.Files.Add("/srv/media/downloads/Gray.Harbor.2011/gray.harbor.mkv");
            Do(stage, Cleanup(stage), Cleanup(stage).DeleteCommand);
        }),
        new("cleanup-nothing-found", InUse, stage =>
        {
            Open(stage, Cleanup(stage));
            Do(stage, Cleanup(stage), Cleanup(stage).PreviewCommand);
        }),

        // Tools
        new("tools", InUse, stage => Open(stage, stage.Model.Tools)),
        new("tools-testing", InUse, stage =>
        {
            stage.World.Server.Gate = new TaskCompletionSource();
            Open(stage, stage.Model.Tools);
            stage.Model.Tools.TestServerCommand.Execute(null);
        }),
        new("tools-plex-refused", InUse, stage =>
        {
            stage.World.Plex.Refusal = "Plex rejected the token (401).";
            Open(stage, stage.Model.Tools);
            stage.Model.Tools.TestPlexCommand.Execute(null);
        }),

        // Settings
        new("settings-first-run", New, stage => Open(stage, stage.Model.Settings)),
        new("settings-server", InUse, stage => Settings(stage, "SshHost")),
        new("settings-plex", InUse, stage =>
        {
            stage.Model.Settings.LoadLibrariesCommand.Execute(null);
            Settings(stage, "PlexMountPrefix");
        }),
        new("settings-plex-refused", InUse, stage =>
        {
            stage.World.Plex.Refusal = "Plex rejected the token (401).";
            stage.Model.Settings.LoadLibrariesCommand.Execute(null);
            Settings(stage, "MoviesLibrary");
        }),
        new("settings-token-help", InUse, stage =>
        {
            Settings(stage, "TokenHelp");
            stage.Model.Settings.ToggleTokenHelpCommand.Execute(null);
            stage.Settle();
            stage.Named<Control>("ShowsLibrary").BringIntoView();
        }),
        new("settings-password", InUse, stage =>
        {
            stage.Model.Settings.SshAuthMethod = SshAuthMethod.Password;
            stage.Model.Settings.SshPassword = "pretend";
            stage.Model.Settings.ShowSecrets = true;
            stage.Model.Settings.TestServerCommand.Execute(null);
            Settings(stage, "TestServer");
        }),
        new("settings-cleanup", InUse, stage => Settings(stage, "CleanupExclusions")),
        new("settings-this-app", InUse, stage =>
        {
            stage.AutoStart.Turn(true);
            Settings(stage, "ThisApp");
        }),
        new("settings-update-ready", InUse, stage =>
        {
            stage.Updater.Offered = "1.4.0";
            _ = stage.Host.Updates.CheckAsync();
            Settings(stage, "ThisApp");
        }),
        new("settings-portable", InUse with { Copy = Copy.Portable }, stage => Settings(stage, "ThisApp")),
        new("settings-demo", InUse with { Copy = Copy.Demo }, stage => Settings(stage, "ThisApp")),

        // Messages
        new("message-settings-unreadable", new StageSetup(Settings: "{ broken")),
        new("message-settings-locked", new StageSetup(Settings: "{ broken", SettingsLocked: true)),
        new("message-secrets-unreadable", InUse with { World = () => new PretendWorld { Secrets = new PretendSecretsFile("broken") } }),
        new("message-scan", InUse, stage => stage.Model.Tools.ScanMoviesCommand.Execute(null)),

        // Updates
        new("update-ready", InUse, stage =>
        {
            stage.Updater.Offered = "1.4.0";
            _ = stage.Host.Updates.CheckAsync();
        }),

        // Sizes
        new("smallest-import", Smallest, stage =>
        {
            LongNames(stage);
            Run(stage, preview: true);
        }),
        new("smallest-first-run", New with { Width = 900, Height = 560 }),
        new("smallest-rename", Smallest, stage =>
        {
            LongShow(stage);
            PreviewShows(stage);
        }),
        new("smallest-cleanup", Smallest, stage =>
        {
            LongShow(stage);
            PreviewCleanup(stage);
        }),
        new("smallest-tools", Smallest, stage => Open(stage, stage.Model.Tools)),
        new("smallest-settings", Smallest, stage => Settings(stage, "SshPrivateKeyPath")),
        new("smallest-this-app", Smallest, stage => Settings(stage, "ThisApp")),
        new("wide-import", Wide, stage =>
        {
            PickShow(stage);
            Run(stage, preview: true);
        }),
        new("wide-rename", Wide, stage => PreviewShows(stage)),
        new("wide-settings", Wide, stage => Open(stage, stage.Model.Settings)),
        new("scale-150-import", InUse with { Scaling = 1.5 }, stage =>
        {
            PickMovie(stage);
            Run(stage, preview: true);
        }),
        new("scale-150-cleanup", InUse with { Scaling = 1.5 }, stage => PreviewCleanup(stage)),
        new("scale-200-settings", InUse with { Scaling = 2 }, stage => Settings(stage, "SshHost")),
    ];

    private static ImportPageViewModel Import(Stage stage) => (ImportPageViewModel)stage.Model.Pages[0];

    private static RenameViewModel Rename(Stage stage) => (RenameViewModel)stage.Model.Pages[1];

    private static CleanupViewModel Cleanup(Stage stage) => (CleanupViewModel)stage.Model.Pages[2];

    private static void Open(Stage stage, PageViewModel page)
    {
        stage.Model.OpenCommand.Execute(page);
        stage.Settle();
    }

    /// <summary>Opens Settings with the named control in sight.</summary>
    private static void Settings(Stage stage, string control)
    {
        Open(stage, stage.Model.Settings);
        stage.Named<Control>(control).BringIntoView();
    }

    private static void Do(Stage stage, WorkPageViewModel page, ICommand command)
    {
        command.Execute(null);
        PretendWorld.WaitFor(stage, () => page.IsIdle);
    }

    /// <summary>A library with some of everything: names to change, a right one, a taken one and one that says nothing.</summary>
    private static void PreviewShows(Stage stage)
    {
        const string season = "/srv/media/shows/Harbor Lights/Season 01/";
        stage.World.Server.Files.Add(season + "harbor.lights.s01e01.720p.mkv", season + "harbor.lights.s01e02.mkv", season + "harbor.lights.s01e03.mkv",
            season + "harbor.lights.s01e04.mkv", season + "harbor.lights.s01e04.en.srt", season + "Trailer.mp4");
        Open(stage, Rename(stage));
        Rename(stage).ChooseCommand.Execute(MediaKind.Show);
        Do(stage, Rename(stage), Rename(stage).PreviewCommand);
    }

    private static void PreviewCleanup(Stage stage)
    {
        foreach (string folder in new[] { "Gray.Harbor.2011", "Old.Show.S02/Extras", "Old.Show.S02/Subs", "Paper Moons (2021)" })
            stage.World.Server.Files.CreateDirectory("/srv/media/downloads/" + folder);
        Open(stage, Cleanup(stage));
        Do(stage, Cleanup(stage), Cleanup(stage).PreviewCommand);
    }

    private static void LongShow(Stage stage)
    {
        string name = string.Join(' ', Enumerable.Repeat("A Very Long Name That Goes On", 6));
        for (int i = 1; i <= 30; i++)
        {
            stage.World.Server.Files.Add($"/srv/media/shows/{name}/Season 01/{name}.s01e{i:00}.mkv");
            stage.World.Server.Files.CreateDirectory($"/srv/media/downloads/{name}/{name} {i:00}");
        }
    }

    private static void Load(Stage stage) => Load(stage, succeeds: true);

    private static void Load(Stage stage, bool succeeds)
    {
        Import(stage).LoadCommand.Execute(null);
        PretendWorld.WaitFor(stage, () => Import(stage).IsIdle);
        if (Import(stage).IsLoaded != succeeds)
            throw new InvalidOperationException("Loading the staging folder went another way than this picture needs.");
    }

    private static void PickMovie(Stage stage)
    {
        Load(stage);
        Import(stage).Selected = Import(stage).Items.Single(item => item.Name.StartsWith("Night", StringComparison.Ordinal));
        Import(stage).Name = "Night Train";
        Import(stage).Year = 2019;
    }

    private static void PickShow(Stage stage)
    {
        Load(stage);
        Import(stage).Selected = Import(stage).Items.Single(item => item.Name.StartsWith("Harbor", StringComparison.Ordinal));
        Import(stage).ChooseCommand.Execute(MediaKind.Show);
        Import(stage).Name = "Harbor Lights";
    }

    private static void LongNames(Stage stage)
    {
        string name = string.Join('.', Enumerable.Repeat("a.very.long.name.that.goes.on", 6));
        for (int i = 1; i <= 30; i++)
            stage.World.Server.Files.Add($"/srv/media/downloads/{name}/{name}.s01e{i:00}.mkv", $"/srv/media/downloads/waiting-{i:00}.mkv");
        Load(stage);
        Import(stage).Selected = Import(stage).Items.Single(item => item.Name == name);
        Import(stage).ChooseCommand.Execute(MediaKind.Show);
    }

    private static void Run(Stage stage, bool preview)
    {
        (preview ? Import(stage).PreviewCommand : Import(stage).ImportCommand).Execute(null);
        PretendWorld.WaitFor(stage, () => Import(stage).IsIdle);
    }
}
