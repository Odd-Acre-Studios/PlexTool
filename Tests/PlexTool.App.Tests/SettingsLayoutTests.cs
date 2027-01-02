using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;

namespace PlexTool.App.Tests;

/// <summary>The whole Settings page can be reached, in a window so small that it has to scroll. Padding on a ScrollViewer once cut off its end.</summary>
public sealed class SettingsLayoutTests
{
    [Theory]
    [InlineData(900, 560)]
    [InlineData(960, 640)]
    [InlineData(950, 1040)]
    [InlineData(1280, 720)]
    public Task TheEndOfThePageCanBeScrolledIntoView(double width, double height) => TestApp.Run(() =>
    {
        using UiHarness ui = new(width: width, height: height);
        ui.Click(ui.RailEntry("Settings"));
        ScrollViewer scroll = ui.Named<ScrollViewer>("SettingsScroll");
        scroll.Extent.Height.Should().BeGreaterThan(scroll.Viewport.Height);

        ui.Window.MouseWheel(new Point(width / 2, height / 2), new Vector(0, -1000));
        ui.Settle();

        Bottom(ui, ui.Named<Border>("ThisApp")).Should().BeLessThanOrEqualTo(Bottom(ui, scroll), "the last card must be fully visible once scrolled to the end");
        ui.Named<ToggleSwitch>("StartWithWindows").TranslatePoint(new Point(0, 0), scroll)!.Value.Y.Should().BePositive();
    });

    private static double Bottom(UiHarness ui, Control control) => control.TranslatePoint(new Point(0, control.Bounds.Height), ui.Window)!.Value.Y + 0.5;
}
