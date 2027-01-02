using Avalonia.Controls;
using PlexTool.App.Screens;
using PlexTool.Core;

namespace PlexTool.App.Tests;

public sealed class ToolsPageTests
{
    [Theory]
    [InlineData("ScanMovies", "3")]
    [InlineData("ScanShows", "7")]
    public Task AScanAsksForTheWholeLibrary(string button, string section) => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: PretendWorld.SetUp).Open("Tools");
        Work(ui, button);

        ui.World.Plex.Scans.Should().Equal((section, null));
        ui.Messages.Should().Equal("Plex library scan triggered.");
    });

    [Fact]
    public Task TheTestsSayHowItWentAndChangeNothing() => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: PretendWorld.SetUp).Open("Tools");
        Work(ui, "TestServer");
        ui.Messages.Should().Equal("Connected to the server. 1 folder in the movies library.");
        Work(ui, "TestPlex");
        ui.Messages.Should().Equal("Connected to Plex. It has 2 libraries.");
        ui.World.Plex.Scans.Should().BeEmpty();
    });

    [Fact]
    public Task ARefusalIsAWarning() => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: PretendWorld.SetUp).Open("Tools");
        ui.World.Plex.Refusal = "Plex rejected the token (401).";
        ui.World.Server.TestResult = new SshTestResult(false, "The server refused the sign-in.", null, false);
        Work(ui, "TestPlex");
        Work(ui, "TestServer");

        ui.Messages.Should().BeEquivalentTo("Plex rejected the token (401).", "The server refused the sign-in.");
        ui.All<Border>().Where(border => border.Classes.Contains("message")).Should().OnlyContain(border => border.Classes.Contains("warning"));
    });

    [Fact]
    public Task OnlyOneThingRunsAtATime() => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: PretendWorld.SetUp).Open("Tools");
        ui.World.Server.Gate = new TaskCompletionSource();
        ui.ClickOn("TestServer");
        ui.Named<Button>("ScanMovies").IsEffectivelyEnabled.Should().BeFalse();
        ui.Named<TextBlock>("Summary").Text.Should().Be("Connecting to the server...");

        ui.World.Server.Gate.SetResult();
        PretendWorld.WaitFor(ui, () => ui.Model.Tools.IsIdle);
        ui.Named<Button>("ScanMovies").IsEffectivelyEnabled.Should().BeTrue();
    });

    private static void Work(UiHarness ui, string button) => ui.Work(button, () => ui.Model.Tools.IsIdle);
}
