using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using PlexTool.App.Screens;
using PlexTool.App.ViewModels;

namespace PlexTool.App.Tests;

public sealed class MessageTests
{
    [Fact]
    public Task ASuccessIsAtTheTopMovesNothingAndClearsByItself() => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        double before = Top(ui, ui.Named<ListBox>("Staging"));
        ui.Press(PhysicalKey.M, RawInputModifiers.Control);

        ui.Messages.Should().Equal("Plex library scan triggered.");
        Top(ui, ui.Named<ItemsControl>("Messages")).Should().Be(0);
        Top(ui, ui.Named<ListBox>("Staging")).Should().Be(before);

        ui.Time.Advance(MessagesViewModel.SuccessStays - TimeSpan.FromSeconds(1));
        ui.Settle();
        ui.Messages.Should().HaveCount(1);
        ui.Time.Advance(TimeSpan.FromSeconds(1));
        ui.Settle();
        ui.Messages.Should().BeEmpty();
    });

    [Fact]
    public Task AnErrorStaysUntilItIsDismissed() => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        ui.World.Server.Failure = new IOException("The server didn't answer.");
        ui.Click(ui.Named<Button>("Load"));
        PretendWorld.WaitFor(ui, () => ui.Messages.Any());
        ui.Time.Advance(TimeSpan.FromHours(1));
        ui.Settle();
        ui.Messages.Should().Equal("The server didn't answer.");

        ui.Click(ui.All<Button>().Single(button => button.Classes.Contains("dismiss")));
        ui.Messages.Should().BeEmpty();
    });

    private static double Top(UiHarness ui, Control control) => control.TranslatePoint(new Point(0, 0), ui.Window)!.Value.Y;
}
