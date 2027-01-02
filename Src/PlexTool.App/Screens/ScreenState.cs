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

        // The pages that still look the old way
        new("rename", InUse, stage => Open(stage, stage.Model.Pages[1])),
        new("rename-preview", InUse, stage =>
        {
            stage.World.Server.Files.Add("/srv/media/movies/Paper Moons (2021)/paper.moons.2021.mkv");
            Open(stage, stage.Model.Pages[1]);
            RenameViewModel page = (RenameViewModel)stage.Model.Pages[1];
            page.PreviewCommand.Execute(null);
            PretendWorld.WaitFor(stage, () => !page.IsBusy);
        }),
        new("cleanup", InUse, stage => Open(stage, stage.Model.Pages[2])),
        new("tools", InUse, stage => Open(stage, stage.Model.Tools)),
        new("settings", InUse, stage => Open(stage, stage.Model.Settings)),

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
        new("smallest-rename", Smallest, stage => Open(stage, stage.Model.Pages[1])),
        new("smallest-settings", Smallest, stage => Open(stage, stage.Model.Settings)),
        new("wide-import", Wide, stage =>
        {
            PickShow(stage);
            Run(stage, preview: true);
        }),
        new("scale-150-import", InUse with { Scaling = 1.5 }, stage =>
        {
            PickMovie(stage);
            Run(stage, preview: true);
        }),
    ];

    private static ImportPageViewModel Import(Stage stage) => (ImportPageViewModel)stage.Model.Pages[0];

    private static void Open(Stage stage, PageViewModel page)
    {
        stage.Model.OpenCommand.Execute(page);
        stage.Settle();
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
