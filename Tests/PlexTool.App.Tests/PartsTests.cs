using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
        Texts(ui).Should().Equal("Show PlexTool (dev)", "Settings", "Quit");
        ui.Window.WindowState = WindowState.Minimized;
        Choose(ui, "Settings");
        ui.Window.WindowState.Should().Be(WindowState.Normal);
        ui.RailEntry("Settings").Classes.Should().Contain("on");

        bool closed = false;
        ui.Window.Closed += (_, _) => closed = true;
        Choose(ui, "Quit");
        closed.Should().BeTrue();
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
                app.Model.Settings.SaveCommand.Execute(null);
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
