using Avalonia.Controls;
using PlexTool.App.Screens;
using PlexTool.App.ViewModels;

namespace PlexTool.App.Tests;

public sealed class CleanupPageTests
{
    private const string Staging = "/srv/media/downloads";

    [Fact]
    public Task APreviewDeletesNothingAndDeleteTakesWhatItListed() => TestApp.Run(() =>
    {
        using UiHarness ui = WithEmptyFolders();
        IReadOnlyList<string> files = ui.World.Server.Files.All;
        ui.Named<Button>("Delete").IsEffectivelyEnabled.Should().BeFalse("there is no preview yet");
        Work(ui, "Preview");

        ui.World.Server.Files.DirectoryExists(Staging + "/Old/Subs").Should().BeTrue();
        ui.Cleanup().Rows.Select(row => row.Path).Should().Equal(Staging + "/Empty", Staging + "/Old/Subs", Staging + "/Old");
        ui.Named<Button>("Delete").Content.Should().Be("Delete 3 folders");

        Work(ui, "Delete");
        ui.World.Server.Files.DirectoryExists(Staging + "/Old").Should().BeFalse();
        ui.World.Server.Files.DirectoryExists(Staging + "/Empty").Should().BeFalse();
        ui.World.Server.Files.DirectoryExists(Staging).Should().BeTrue();
        ui.World.Server.Files.All.Should().Equal(files, "files are never touched");
        ui.Messages.Should().Equal("Deleted 3 empty folders.");
        ui.Named<Button>("Delete").IsEffectivelyEnabled.Should().BeFalse();
    });

    /// <summary>A download that started after the preview is safe, and a folder that became empty since isn't deleted unseen.</summary>
    [Fact]
    public Task OnlyListedFoldersThatAreStillEmptyAreDeleted() => TestApp.Run(() =>
    {
        using UiHarness ui = WithEmptyFolders();
        Work(ui, "Preview");
        ui.World.Server.Files.Add(Staging + "/Empty/new.mkv");
        ui.World.Server.Files.CreateDirectory(Staging + "/Later");
        Work(ui, "Delete");

        ui.World.Server.Files.FileExists(Staging + "/Empty/new.mkv").Should().BeTrue();
        ui.World.Server.Files.DirectoryExists(Staging + "/Later").Should().BeTrue();
        ui.Messages.Should().Equal("Deleted 2 empty folders. 1 folder stayed.");
        ui.Cleanup().Rows.Single(row => row.State == CleanupRowState.Kept).Path.Should().Be(Staging + "/Empty");
    });

    [Fact]
    public Task AFolderThatCannotBeDeletedDoesNotStopTheOthers() => TestApp.Run(() =>
    {
        using UiHarness ui = WithEmptyFolders();
        ui.World.Server.Files.Stuck = Staging + "/Old/Subs";
        Work(ui, "Preview");
        Work(ui, "Delete");

        ui.World.Server.Files.DirectoryExists(Staging + "/Empty").Should().BeFalse();
        ui.World.Server.Files.DirectoryExists(Staging + "/Old/Subs").Should().BeTrue();
        ui.Cleanup().Rows.Count(row => row.State == CleanupRowState.Failed).Should().Be(2, "its parent isn't empty then");
    });

    [Fact]
    public Task TheChoicesDecideWhatIsFoundAndForgetThePreview() => TestApp.Run(() =>
    {
        using UiHarness ui = WithEmptyFolders();
        Work(ui, "Preview");
        ui.ClickOn("Prune");
        ui.Cleanup().Rows.Should().BeEmpty("the preview was made with other choices");
        Work(ui, "Preview");
        ui.Cleanup().Rows.Select(row => row.Path).Should().Equal(Staging + "/Empty", Staging + "/Old/Subs");

        ui.Fill("Exclusions", "Emp*");
        Work(ui, "Preview");
        ui.Cleanup().Rows.Select(row => row.Path).Should().Equal(Staging + "/Old/Subs");

        ui.World.Server.Files.Changed = StoppedClock.Moment.AddMinutes(-5);
        ui.Fill("MinAge", "10");
        Work(ui, "Preview");
        ui.Cleanup().Rows.Should().BeEmpty("they changed five minutes ago");
        ui.Named<TextBlock>("Summary").Text.Should().Be("No empty folders were found.");
    });

    [Fact]
    public Task AnotherFolderOfTheServerCanBeCleaned() => TestApp.Run(() =>
    {
        using UiHarness ui = WithEmptyFolders();
        ui.World.Server.Files.CreateDirectory("/srv/other/Nothing here");
        ui.ClickOn("Custom");
        ui.Fill("CustomPath", " /srv//other/ ");
        Work(ui, "Preview");

        ui.Cleanup().Rows.Select(row => row.Path).Should().Equal("/srv/other/Nothing here");
    });

    [Theory]
    [InlineData("")]
    [InlineData("/")]
    [InlineData("//")]
    [InlineData("srv/media")]
    [InlineData("/srv/../etc")]
    [InlineData("/srv/./media")]
    [InlineData("/srv/media /x")]
    [InlineData("~/media")]
    public Task APathThatCannotBeTrustedIsRefusedBeforeConnecting(string path) => TestApp.Run(() =>
    {
        using UiHarness ui = WithEmptyFolders();
        ui.ClickOn("Custom");
        ui.Fill("CustomPath", path);
        Work(ui, "Preview");

        ui.Messages.Should().Equal("Enter the whole path of a folder on the server, such as /srv/media/downloads.");
        ui.World.Server.LastUsed.Should().BeNull();
    });

    [Fact]
    public Task EmptyFoldersOfThisPcAreDeletedOnTheDisk() => TestApp.Run(() =>
    {
        using TemporaryFolder folder = new();
        string empty = Directory.CreateDirectory(Path.Combine(folder.Root, "Empty")).FullName;
        string full = Directory.CreateDirectory(Path.Combine(folder.Root, "Full")).FullName;
        File.WriteAllText(Path.Combine(full, "a.txt"), "a");
        Directory.SetLastWriteTimeUtc(empty, StoppedClock.Moment.UtcDateTime.AddDays(-1));
        using UiHarness ui = new UiHarness().Open("Cleanup");
        ui.ClickOn("ThisPc");
        ui.Fill("LocalRoot", folder.Root);
        Work(ui, "Preview");
        Directory.Exists(empty).Should().BeTrue();
        Work(ui, "Delete");

        Directory.Exists(empty).Should().BeFalse();
        File.Exists(Path.Combine(full, "a.txt")).Should().BeTrue();
    });

    /// <summary>The page starts with the defaults and takes new ones over, but another setting doesn't undo what was chosen here.</summary>
    [Fact]
    public Task TheDefaultsComeFromTheSettings() => TestApp.Run(() =>
    {
        using UiHarness ui = WithEmptyFolders();
        ui.Cleanup().MinAgeMinutes.Should().Be(ui.Host.Settings.Current.CleanupMinAgeMinutes);
        ui.ClickOn("Prune");
        bool chosen = ui.Cleanup().PruneParents;
        ui.Open("Settings");
        ui.Fill("SshHost", "other.example.com");
        ui.Cleanup().PruneParents.Should().Be(chosen);

        ui.Fill("CleanupExclusions", "Keep me");
        ui.Open("Cleanup");
        ui.Named<TextBox>("Exclusions").Text.Should().Be("Keep me");
    });

    private static UiHarness WithEmptyFolders()
    {
        UiHarness ui = new(settings: PretendWorld.SetUp);
        ui.World.Server.Files.CreateDirectory(Staging + "/Old/Subs");
        ui.World.Server.Files.CreateDirectory(Staging + "/Empty");
        return ui.Open("Cleanup");
    }

    private static void Work(UiHarness ui, string button) => ui.Work(button, () => ui.Cleanup().IsIdle);
}
