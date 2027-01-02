using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PlexTool.App.Screens;
using PlexTool.App.ViewModels;
using PlexTool.App.Views;
using PlexTool.App.Services;
using PlexTool.Core;
using PlexTool.Core.Updates;
using PlexTool.Core.Windows;
using PlexTool.Platform;

namespace PlexTool.App.Tests;

/// <summary>The shared parts inside the running app.</summary>
public sealed class PartsTests
{
    private const string NoSwitch = "This app was made without Start with Windows.";

    private static WindowPlacement? Saved(UiHarness ui) => ui.Host.Settings.Current.Window;

    [Fact]
    public Task TheWindowComesBackWhereItWas() => TestApp.Run(() =>
    {
        string? file;
        using (UiHarness ui = new())
        {
            ui.Window.Position = new PixelPoint(210, 120);
            (ui.Window.Width, ui.Window.Height) = (1000, 700);
            ui.Settle();
            Saved(ui)?.X.Should().NotBe(210, "it waits until the window stops changing");
            ui.Time.Advance(WindowKeeper.SaveAfter);
            ui.Settle();
            Saved(ui).Should().Be(new WindowPlacement(210, 120, 1000, 700));
            ui.Window.Position = new PixelPoint(215, 125);
            ui.Dispose();
            file = ui.SettingsFile.Text;
        }

        using UiHarness again = new(settings: file);
        again.Window.Position.Should().Be(new PixelPoint(215, 125));
        again.Window.ClientSize.Should().Be(new Size(1000, 700));
    });

    [Theory]
    [InlineData(WindowState.Maximized, true)]
    [InlineData(WindowState.Minimized, false)]
    [InlineData(WindowState.FullScreen, false)]
    public Task OnlyMaximizedIsRememberedAsAState(WindowState state, bool maximized) => TestApp.Run(() =>
    {
        using UiHarness ui = new();
        ui.Window.WindowState = state;
        ui.Time.Advance(WindowKeeper.SaveAfter);
        ui.Settle();

        Saved(ui)!.Maximized.Should().Be(maximized);
        Saved(ui)!.Width.Should().Be(1280);
    });

    [Fact]
    public Task FullScreenFromMaximizedStillComesBackMaximized() => TestApp.Run(() =>
    {
        using UiHarness ui = new();
        ui.Window.WindowState = WindowState.Maximized;
        ui.Time.Advance(WindowKeeper.SaveAfter);
        ui.Settle();
        ui.Window.WindowState = WindowState.FullScreen;
        ui.Time.Advance(WindowKeeper.SaveAfter);
        ui.Settle();

        Saved(ui)!.Maximized.Should().BeTrue();
    });

    [Fact]
    public Task AnErrorOnTheUiThreadIsLoggedAndShownAndTheAppGoesOn() => TestApp.Run(() =>
    {
        using UiHarness ui = new();
        Dispatcher.UIThread.Post(() => throw new InvalidOperationException("The sample broke."));
        ui.Settle();

        ui.Messages.Should().ContainSingle().Which.Should().Contain("The sample broke.");
        ui.Log.Lines.Should().Contain(line => line.StartsWith("Crash: UI thread") && line.Contains("The sample broke."));
        ui.Click(ui.RailEntry("Settings"));
        ui.RailEntry("Settings").Classes.Should().Contain("on");
    });

    [Fact]
    public Task UnreadableSettingsAreToldToTheUser() => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: "{ broken");

        ui.Messages.Should().ContainSingle().Which.Should().Contain("The old file is kept as");
        ui.Log.Lines.Should().Contain(line => line.StartsWith("Settings:"));
    });

    [Fact]
    public Task AReadyUpdateTurnsTheVersionIntoTheButtonThatInstallsIt() => TestApp.Run(() =>
    {
        using UiHarness ui = new(installed: true);
        ui.Updater.Offered = "1.4.0";
        ui.Named<Button>("Version").Content.Should().Be("Version " + AppHost.Version);
        ui.Time.Advance(UpdateService.FirstCheck);
        ui.Settle();
        ui.Named<Button>("Version").Content.Should().Be("Restart and install");

        bool closed = false;
        ui.Window.Closed += (_, _) => closed = true;
        ui.Click(ui.Named<Button>("Version"));
        closed.Should().BeTrue();
        ui.Shell.Opened.Should().BeEmpty();
        ui.Updater.Installs.Should().BeEmpty("the app saves first");
        ui.Running.Dispose();
        ui.Updater.Installs.Should().Equal(true);
    });

    [Fact]
    public Task AVersionCanBeSkippedAndAskedForAgain() => TestApp.Run(() =>
    {
        using UiHarness ui = new(installed: true);
        ui.Updater.Offered = "1.4.0";
        ui.Click(ui.RailEntry("Settings"));
        ui.Named<Button>("SkipUpdate").IsEffectivelyVisible.Should().BeFalse();
        ui.ClickOn("CheckForUpdates");
        ui.ClickOn("SkipUpdate");
        ui.Host.Settings.Current.SkippedUpdateVersion.Should().Be("1.4.0");
        ((string)ui.Named<Button>("Version").Content!).Should().StartWith("Version ");

        ui.ClickOn("CheckForUpdates");
        ui.Named<Button>("SkipUpdate").IsEffectivelyVisible.Should().BeTrue();
        ui.Host.Settings.Current.SkippedUpdateVersion.Should().BeNull();
    });

    [Fact]
    public Task TheCardChecksForUpdatesAndOnlyInstalledCopiesCan() => TestApp.Run(() =>
    {
        using UiHarness ui = new(installed: true);
        ui.Click(ui.RailEntry("Settings"));
        ui.ClickOn("CheckForUpdates");
        ui.Named<TextBlock>("UpdateText").Text.Should().Be("This is the newest version.");

        using UiHarness dev = new();
        dev.Click(dev.RailEntry("Settings"));
        dev.Named<Button>("CheckForUpdates").IsEffectivelyEnabled.Should().BeFalse();
    });

    [Fact(Skip = NoSwitch, SkipType = typeof(AppHost), SkipUnless = nameof(AppHost.OffersStartWithWindows))]
    public Task StartWithWindowsFollowsTheSwitch() => TestApp.Run(() =>
    {
        using UiHarness ui = new(installed: true);
        ui.Click(ui.RailEntry("Settings"));
        ToggleSwitch start = ui.Named<ToggleSwitch>("StartWithWindows");
        start.IsChecked.Should().BeFalse("it is off until the user wants it");
        ui.ClickOn("StartWithWindows");
        ui.AutoStart.IsOn.Should().BeTrue();
        ui.ClickOn("StartWithWindows");
        ui.AutoStart.IsOn.Should().BeFalse();
    });

    [Fact(Skip = NoSwitch, SkipType = typeof(AppHost), SkipUnless = nameof(AppHost.OffersStartWithWindows))]
    public Task AFailedStartWithWindowsIsToldAndTheSwitchGoesBack() => TestApp.Run(() =>
    {
        using UiHarness ui = new(installed: true);
        ui.AutoStart.Failure = new UnauthorizedAccessException("Blocked by policy.");
        ui.Click(ui.RailEntry("Settings"));
        ui.ClickOn("StartWithWindows");

        ui.Messages.Should().ContainSingle().Which.Should().Contain("Blocked by policy.");
        ui.Named<ToggleSwitch>("StartWithWindows").IsChecked.Should().BeFalse();
    });

    [Fact(Skip = NoSwitch, SkipType = typeof(AppHost), SkipUnless = nameof(AppHost.OffersStartWithWindows))]
    public Task TheCardSaysWhenStartWithWindowsCannotWork() => TestApp.Run(() =>
    {
        using UiHarness blocked = new(installed: true);
        blocked.AutoStart.Turn(true);
        blocked.AutoStart.IsBlockedByWindows = true;
        blocked.Click(blocked.RailEntry("Settings"));
        blocked.Named<TextBlock>("StartWithWindowsHelp").Text.Should().Contain("Task Manager");

        using UiHarness portable = new(portable: true);
        portable.Click(portable.RailEntry("Settings"));
        portable.Named<ToggleSwitch>("StartWithWindows").IsEffectivelyEnabled.Should().BeFalse();
        portable.Named<TextBlock>("StartWithWindowsHelp").Text.Should().Be("Only an installed copy can start with Windows.");
    });

    [Fact]
    public Task AnAppWithoutStartWithWindowsHasNoSwitch() => TestApp.Run(() =>
    {
        using UiHarness ui = new();
        Window window = new() { Content = new ThisAppView { DataContext = new ThisAppViewModel(
            new ThisApp("App", "1.0.0", false, null, null, OffersStartWithWindows: false), ui.Host.Updates, ui.Shell, null, ui.Host.Log, ui.Running.Model.Messages) } };
        window.Show();
        ui.Settle();
        window.GetVisualDescendants().OfType<ToggleSwitch>().Should().OnlyContain(control => !control.IsEffectivelyVisible);
        window.Close();
    });

    [Fact]
    public Task APortableCopyRemembersTheWindowOnEachPc() => TestApp.Run(() =>
    {
        string? file = MoveTo(null, "DESK", new PixelPoint(210, 120));
        file = MoveTo(file, "LAPTOP", new PixelPoint(30, 40));

        using UiHarness desk = new(settings: file, portable: true, pc: "DESK");
        desk.Window.Position.Should().Be(new PixelPoint(210, 120));
        using UiHarness laptop = new(settings: file, portable: true, pc: "LAPTOP");
        laptop.Window.Position.Should().Be(new PixelPoint(30, 40));
        laptop.Host.Title.Should().Be("PlexTool");
    });

    private static string? MoveTo(string? settings, string pc, PixelPoint place)
    {
        UiHarness ui = new(settings: settings, portable: true, pc: pc);
        ui.Window.Position = place;
        ui.Dispose();
        return ui.SettingsFile.Text;
    }

    [Fact]
    public Task TheTrayMenuShowsTheWindowOpensSettingsAndQuits() => TestApp.Run(() =>
    {
        using UiHarness ui = new();
        Texts(ui).Should().Equal("Show PlexTool (dev)", "Scan the movies", "Scan the shows", "Settings", "Quit");
        ui.Window.WindowState = WindowState.Minimized;
        Choose(ui, "Settings");
        ui.Window.WindowState.Should().Be(WindowState.Normal);
        ui.RailEntry("Settings").Classes.Should().Contain("on");

        bool closed = false;
        ui.Window.Closed += (_, _) => closed = true;
        Choose(ui, "Quit");
        closed.Should().BeTrue();
    });

    [Theory]
    [InlineData("Scan the movies", "3")]
    [InlineData("Scan the shows", "7")]
    public Task AScanFromTheTrayShowsTheWindowWithTheAnswer(string action, string section) => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        ui.Window.WindowState = WindowState.Minimized;
        Choose(ui, action);

        ui.Window.WindowState.Should().Be(WindowState.Normal);
        ui.World.Plex.Scans.Should().Equal((section, null));
        ui.Messages.Should().Equal("Plex library scan triggered.");
    });

    [Fact]
    public Task TheTrayMenuFollowsTheUpdate() => TestApp.Run(() =>
    {
        using UiHarness ui = new(installed: true);
        ui.Updater.Offered = "1.4.0";
        Texts(ui).Should().Contain("Check for updates");
        Choose(ui, "Check for updates");
        Texts(ui).Should().Contain("Restart and install 1.4.0").And.NotContain("Check for updates");
    });

    [Fact]
    public Task TheRealAppKeepsItsSettingsAndLogInItsFolder() => TestApp.Run(() =>
    {
        string folder = Path.Combine(Path.GetTempPath(), "PlexTool.Tests", Guid.NewGuid().ToString("N"));
        AppPaths paths = new(folder);
        try
        {
            RunOnce(paths, app =>
            {
                app.Model.Settings.SshHost = "a.example.com";
            });
            RunOnce(paths, app => app.Model.Settings.SshHost.Should().Be("a.example.com"));

            string log = File.ReadAllText(Path.Combine(paths.Logs, "plextool.log"));
            log.Should().Contain("version " + AppHost.Version + " started (dev)").And.Contain("stopped").And.NotContain("Crash");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    });

    private static void RunOnce(AppPaths paths, Action<RunningApp> use)
    {
        using RunningApp app = new(AppHost.CreateReal(Copy.Dev, paths, new VelopackUpdater(AppHost.RepositoryUrl), Path.Combine(paths.Root, "none")));
        app.Window.Show();
        Dispatcher.UIThread.RunJobs();
        use(app);
        app.Window.Close();
    }

    private static List<string> Texts(UiHarness ui) =>
        [.. ui.Running.Tray.Menu.Items.OfType<NativeMenuItem>().Where(item => item is not NativeMenuItemSeparator).Select(item => item.Header!)];

    private static void Choose(UiHarness ui, string text)
    {
        NativeMenuItem item = ui.Running.Tray.Menu.Items.OfType<NativeMenuItem>().Single(item => item.Header == text);
        item.Command!.Execute(null);
        ui.Settle();
    }
}
