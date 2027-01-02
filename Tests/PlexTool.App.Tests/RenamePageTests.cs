using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using PlexTool.App.Screens;
using PlexTool.App.ViewModels;

namespace PlexTool.App.Tests;

public sealed class RenamePageTests
{
    private const string Season = "/srv/media/shows/Harbor Lights/Season 01/";

    [Fact]
    public Task APreviewChangesNothingAndRenameDoesWhatItSaid() => TestApp.Run(() =>
    {
        using UiHarness ui = WithShows();
        IReadOnlyList<string> before = ui.World.Server.Files.All;
        Work(ui, "Preview");

        ui.World.Server.Files.All.Should().Equal(before);
        ui.Named<TextBlock>("Summary").Text.Should().Be("2 to rename, 1 already correct, 1 whose name is taken, 1 without an episode.");
        ui.Named<Button>("Rename").Content.Should().Be("Rename 2 files");

        Work(ui, "Rename");
        ui.World.Server.Files.All.Should().Contain([Season + "Harbor Lights - S01E02.mkv", Season + "Harbor Lights - S01E03.mkv", Season + "harbor.s01e01.again.mkv", Season + "Trailer.mkv"])
            .And.NotContain(Season + "harbor.s01e02.mkv").And.HaveCount(before.Count);
        ui.Messages.Should().Equal("Renamed 2 files.");
        ui.Named<Button>("Rename").IsEffectivelyEnabled.Should().BeFalse("nothing is left to rename");
    });

    [Fact]
    public Task OnlyThePickedRowsAreRenamedAndTheRestStaysLeftOut() => TestApp.Run(() =>
    {
        using UiHarness ui = WithShows();
        Work(ui, "Preview");
        ui.Click(Row(ui, "S01E02"));
        ui.Named<TextBlock>("Picked").Text.Should().Be("1 of 2 picked");
        Work(ui, "Rename");

        ui.World.Server.Files.All.Should().Contain(Season + "harbor.s01e02.mkv").And.Contain(Season + "Harbor Lights - S01E03.mkv");
        ui.Messages.Should().Equal("Renamed 1 file.");
        ui.Named<TextBlock>("Picked").Text.Should().Be("0 of 1 picked");
    });

    /// <summary>The name is part of the checkbox, the space bar works too, and a picked row is lit.</summary>
    [Fact]
    public Task ARowIsPickedByItsNameAndByTheSpaceBar() => TestApp.Run(() =>
    {
        using UiHarness ui = WithShows();
        Work(ui, "Preview");
        CheckBox row = Row(ui, "S01E02");
        Border lit = row.GetVisualAncestors().OfType<Border>().First(border => border.Classes.Contains("pick"));
        Color().A.Should().BeGreaterThan(0);

        ui.Click(row.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text!.Contains("S01E02")));
        row.IsChecked.Should().BeFalse();
        ui.PointAt(ui.Named<Button>("PickAll"));
        Color().A.Should().Be(0);
        ui.Press(PhysicalKey.Space);
        row.IsChecked.Should().BeTrue();

        Color Color() => ((ISolidColorBrush)lit.Background!).Color;
    });

    [Fact]
    public Task AllAndNonePickOnlyWhatCanBeRenamed() => TestApp.Run(() =>
    {
        using UiHarness ui = WithShows();
        Work(ui, "Preview");
        ui.ClickOn("PickNone");
        ui.Named<TextBlock>("Picked").Text.Should().Be("0 of 2 picked");
        ui.Named<Button>("Rename").IsEffectivelyEnabled.Should().BeFalse();

        ui.ClickOn("PickAll");
        ui.Named<TextBlock>("Picked").Text.Should().Be("2 of 2 picked");
        ui.All<CheckBox>().Where(row => row.DataContext is RenameRowViewModel { CanRename: false }).Should().HaveCount(3).And.OnlyContain(row => row.IsChecked == false && !row.IsEffectivelyEnabled);
    });

    [Fact]
    public Task AFileThatCannotBeRenamedDoesNotStopTheOthers() => TestApp.Run(() =>
    {
        using UiHarness ui = WithShows();
        Work(ui, "Preview");
        ui.World.Server.Files.Stuck = Season + "harbor.s01e02.mkv";
        Work(ui, "Rename");

        ui.World.Server.Files.All.Should().Contain(Season + "harbor.s01e02.mkv").And.Contain(Season + "Harbor Lights - S01E03.mkv");
        ui.Messages.Should().Equal("Renamed 1 file. 1 file couldn't be renamed and kept the old name.");
    });

    /// <summary>Someone else took the name after the preview. Nothing is ever overwritten.</summary>
    [Fact]
    public Task ANameTakenAfterThePreviewIsNotOverwritten() => TestApp.Run(() =>
    {
        using UiHarness ui = WithShows();
        Work(ui, "Preview");
        ui.World.Server.Files.Add(Season + "Harbor Lights - S01E02.mkv");
        Work(ui, "Rename");

        ui.World.Server.Files.All.Should().Contain([Season + "harbor.s01e02.mkv", Season + "Harbor Lights - S01E02.mkv"]);
    });

    [Theory]
    [InlineData("Movies")]
    [InlineData("ThisPc")]
    public Task AnotherChoiceForgetsThePreview(string choice) => TestApp.Run(() =>
    {
        using UiHarness ui = WithShows();
        Work(ui, "Preview");
        ui.ClickOn(choice);

        ui.Rename().Rows.Should().BeEmpty();
        ui.Named<Button>("Rename").IsEffectivelyEnabled.Should().BeFalse();
    });

    [Fact]
    public Task AFolderOfThisPcIsRenamedOnTheDisk() => TestApp.Run(() =>
    {
        using TemporaryFolder folder = new();
        string movie = Directory.CreateDirectory(Path.Combine(folder.Root, "Night Train (2019)")).FullName;
        File.WriteAllText(Path.Combine(movie, "night.train.2019.1080p.mkv"), "the movie");
        using UiHarness ui = new UiHarness().Open("Rename");
        ui.ClickOn("ThisPc");
        ui.Fill("LocalRoot", "  " + folder.Root + "\\ ");
        Work(ui, "Preview");
        Work(ui, "Rename");

        Directory.GetFiles(movie).Should().Equal(Path.Combine(movie, "Night Train (2019).mkv"));
        File.ReadAllText(Path.Combine(movie, "Night Train (2019).mkv")).Should().Be("the movie");
    });

    [Theory]
    [InlineData("", "Choose a folder on this PC first.")]
    [InlineData("   ", "Choose a folder on this PC first.")]
    [InlineData("Movies", @"Enter the whole path of the folder, such as D:\Media\Movies.")]
    [InlineData(@"..\..\Movies", @"Enter the whole path of the folder, such as D:\Media\Movies.")]
    [InlineData(@"C:\Nowhere\At All; rm -rf", "That folder doesn't exist on this PC.")]
    public Task AFolderThatCannotBeUsedIsTold(string path, string message) => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness().Open("Rename");
        ui.ClickOn("ThisPc");
        ui.Fill("LocalRoot", path);
        Work(ui, "Preview");

        ui.Messages.Should().Equal(message);
    });

    [Fact]
    public Task WithoutAServerThePageOffersTheSettings() => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness().Open("Rename");
        ui.Named<Button>("Preview").IsEffectivelyEnabled.Should().BeFalse();
        ui.ClickOn("OpenSettings");

        ui.RailEntry("Settings").Classes.Should().Contain("on");
    });

    private static UiHarness WithShows()
    {
        UiHarness ui = new(settings: PretendWorld.SetUp);
        ui.World.Server.Files.Add(Season + "harbor.s01e02.mkv", Season + "harbor.s01e03.mkv", Season + "harbor.s01e01.again.mkv", Season + "Trailer.mkv");
        ui.Open("Rename");
        ui.ClickOn("Shows");
        return ui;
    }

    private static void Work(UiHarness ui, string button) => ui.Work(button, () => ui.Rename().IsIdle);

    private static CheckBox Row(UiHarness ui, string name) =>
        ui.All<CheckBox>().Single(row => row.DataContext is RenameRowViewModel { CanRename: true } file && file.Title.Contains(name));
}
