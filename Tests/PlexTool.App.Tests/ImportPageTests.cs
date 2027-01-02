using Avalonia.Controls;
using Avalonia.Input;
using PlexTool.App.Screens;
using PlexTool.App.ViewModels;

namespace PlexTool.App.Tests;

/// <summary>The Import page with real clicks and keys, against a server in memory.</summary>
public sealed class ImportPageTests
{
    private const string Staging = "/srv/media/downloads/";

    [Fact]
    public Task AMovieGoesFromStagingIntoTheLibrary() => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        Load(ui);
        Pick(ui, "Night.Train.2019.1080p");
        ui.Named<TextBox>("TitleBox").Text.Should().Be("Night.Train.2019.1080p", "the name is a start for the title");
        Retype(ui, ui.Named<TextBox>("TitleBox"), "Night Train");
        Retype(ui, ui.Named<NumericUpDown>("Year"), "2019");
        ui.Press(PhysicalKey.Tab);

        IReadOnlyList<string> before = ui.World.Server.Files.All;
        Click(ui, "Preview");
        Rows(ui).Should().Equal(("Night Train (2019).mkv", "Will move"), ("Night Train (2019).en.srt", "Will move"));
        ui.World.Server.Files.All.Should().Equal(before, "a preview changes nothing");
        ui.World.Plex.Scans.Should().BeEmpty();

        Click(ui, "Import");
        ui.World.Server.Files.All.Should().Contain(["/srv/media/movies/Night Train (2019)/Night Train (2019).mkv", "/srv/media/movies/Night Train (2019)/Night Train (2019).en.srt",
            Staging + "Night.Train.2019.1080p/readme.txt"], "other files stay").And.HaveSameCount(before);
        Rows(ui).Should().OnlyContain(row => row.State == "Moved");
        ui.World.Plex.Scans.Should().Equal(("3", "/mnt/media/movies/Night Train (2019)"));
        ui.Messages.Should().ContainSingle().Which.Should().StartWith("Imported 2 files into /srv/media/movies/Night Train (2019).");
    });

    [Fact]
    public Task AShowLeavesWhatItCannotPlaceAndNeverReplacesAnything() => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        Load(ui);
        Pick(ui, "Harbor.Lights.S01");
        ui.Click(ui.Named<Button>("Show"));
        ui.Named<NumericUpDown>("Year").IsEffectivelyVisible.Should().BeFalse();
        Retype(ui, ui.Named<TextBox>("TitleBox"), "Harbor Lights");
        ui.World.Server.Files.Stuck = Staging + "Harbor.Lights.S01/Harbor.Lights.S01E03.mkv";
        Click(ui, "Import");

        Rows(ui).Select(row => row.State).Should().Equal("No episode", "Name taken", "Moved", "Failed");
        ui.World.Server.Files.All.Should().Contain(["/srv/media/shows/Harbor Lights/Season 01/Harbor Lights - S01E02.mkv", Staging + "Harbor.Lights.S01/Harbor.Lights.S01E01.mkv"]);
        ui.World.Plex.Scans.Should().Equal(("7", "/mnt/media/shows/Harbor Lights"));
        ui.Messages.Should().ContainSingle().Which.Should().Contain("3 files stayed in staging");
    });

    [Fact]
    public Task AnEmptiedStagingFolderIsRemovedOnlyWhenAskedFor() => TestApp.Run(() =>
    {
        foreach (bool remove in new[] { true, false })
        {
            using UiHarness ui = new(settings: PretendWorld.SetUp);
            ui.World.Server.Files.Delete(Staging + "Night.Train.2019.1080p/readme.txt");
            Load(ui);
            Pick(ui, "Night.Train.2019.1080p");
            if (!remove)
                ui.Click(ui.Named<CheckBox>("RemoveSource"));
            Click(ui, "Import");

            ui.World.Server.Files.DirectoryExists(Staging + "Night.Train.2019.1080p").Should().Be(!remove);
            Names(ui).Contains("Night.Train.2019.1080p").Should().Be(!remove);
        }
    });

    [Fact]
    public Task WithoutTheBoxPlexIsNotAskedToScan() => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        Load(ui);
        Pick(ui, "paper.moons.2021.mp4");
        ui.Named<TextBox>("TitleBox").Text.Should().Be("paper.moons.2021");
        ui.Click(ui.Named<CheckBox>("Scan"));
        Click(ui, "Import");

        ui.World.Plex.Scans.Should().BeEmpty();
        Names(ui).Should().NotContain("paper.moons.2021.mp4");
    });

    [Fact]
    public Task ARefusedScanIsToldAfterTheImport() => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        ui.World.Plex.Refusal = "Plex rejected the token - scan not triggered.";
        Load(ui);
        Pick(ui, "paper.moons.2021.mp4");
        Click(ui, "Import");

        ui.Messages.Should().ContainSingle().Which.Should().StartWith("Imported 1 file").And.EndWith("Plex rejected the token - scan not triggered.");
    });

    [Fact]
    public Task ChangingAChoiceTakesTheOldPreviewAway() => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        Load(ui);
        Pick(ui, "Night.Train.2019.1080p");
        Click(ui, "Preview");
        Rows(ui).Should().HaveCount(2);
        ui.Click(ui.Named<Button>("Show"));

        Rows(ui).Should().BeEmpty();
    });

    [Fact]
    public Task NothingCanBeStartedTwiceOrBeforeSomethingIsPicked() => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        ui.Named<Button>("Import").IsEffectivelyEnabled.Should().BeFalse();
        ui.Named<Button>("Preview").IsEffectivelyEnabled.Should().BeFalse();

        ui.World.Server.Gate = new TaskCompletionSource();
        ui.Click(ui.Named<Button>("Load"));
        ui.Named<Button>("Load").IsEffectivelyEnabled.Should().BeFalse();
        ui.Named<TextBlock>("Summary").Text.Should().Be("Looking in the staging folder...");
        ui.World.Server.Gate.SetResult();
        WaitUntilIdle(ui);
        ui.Named<Button>("Load").IsEffectivelyEnabled.Should().BeTrue();
    });

    [Theory]
    [InlineData("", "Enter a title first.")]
    [InlineData("   ", "Enter a title first.")]
    public Task AMissingTitleIsTold(string title, string message) => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        Load(ui);
        Pick(ui, "paper.moons.2021.mp4");
        Retype(ui, ui.Named<TextBox>("TitleBox"), title);
        IReadOnlyList<string> before = ui.World.Server.Files.All;
        Click(ui, "Import");

        ui.Messages.Should().Equal(message);
        ui.World.Server.Files.All.Should().Equal(before);
    });

    /// <summary>A title is typed by hand and becomes a folder on the server.</summary>
    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("a/b")]
    [InlineData("  Spaces  around ")]
    [InlineData("x; rm -rf /")]
    public Task ATitleNeverLeavesTheLibrary(string title) => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        Load(ui);
        Pick(ui, "paper.moons.2021.mp4");
        Retype(ui, ui.Named<TextBox>("TitleBox"), title);
        Click(ui, "Import");

        string moved = ui.World.Server.Files.All.Single(file => file.EndsWith(".mp4"));
        string[] parts = moved.Split('/');
        moved.Should().StartWith("/srv/media/movies/");
        parts.Should().HaveCount(6).And.NotContain("..").And.OnlyContain(part => part == part.Trim());
    });

    [Fact]
    public Task NoConnectionIsToldAndTheListStays() => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        Load(ui);
        ui.World.Server.Failure = new IOException("The server didn't answer.");
        Load(ui);

        ui.Messages.Should().Equal("The server didn't answer.");
        Names(ui).Should().HaveCount(3);
    });

    [Fact]
    public Task ANewUserIsSentToSettings() => TestApp.Run(() =>
    {
        using UiHarness ui = new();
        ui.Named<Button>("Load").IsEffectivelyVisible.Should().BeFalse();
        ui.Click(ui.Named<Button>("OpenSettings"));

        ui.RailEntry("Settings").Classes.Should().Contain("on");
    });

    private static void Load(UiHarness ui) => Click(ui, "Load");

    private static void Click(UiHarness ui, string button)
    {
        ui.Named<Button>(button).IsEffectivelyEnabled.Should().BeTrue();
        ui.Click(ui.Named<Button>(button));
        WaitUntilIdle(ui);
    }

    private static void WaitUntilIdle(UiHarness ui) => PretendWorld.WaitFor(ui, () => ((ImportPageViewModel)ui.Model.Pages[0]).IsIdle);

    private static void Pick(UiHarness ui, string name)
    {
        ListBox list = ui.Named<ListBox>("Staging");
        ui.Click(list.ContainerFromIndex(Names(ui).IndexOf(name))!);
    }

    private static void Retype(UiHarness ui, Control box, string text)
    {
        ui.Click(box is NumericUpDown ? ui.All<TextBox>().Single(part => part.TemplatedParent == box) : box);
        ui.Press(PhysicalKey.A, RawInputModifiers.Control);
        ui.Press(PhysicalKey.Delete);
        if (text.Length > 0)
            ui.Type(text);
    }

    private static List<string> Names(UiHarness ui) => [.. ui.Named<ListBox>("Staging").Items.Cast<StagingItem>().Select(item => item.Name)];

    private static List<(string Title, string State)> Rows(UiHarness ui) => [.. ui.Named<ListBox>("Files").Items.Cast<ImportRow>().Select(row => (row.Title, row.StateText))];
}
