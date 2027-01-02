using Avalonia;
using Avalonia.Controls;

namespace PlexTool.App.Tests;

/// <summary>
/// The Save button on the Settings page must never overlap the content that scrolls above it, in a window so small that it has to scroll.
/// </summary>
public sealed class SettingsLayoutTests
{
    [Theory]
    [InlineData(900, 560)]
    [InlineData(960, 640)]
    [InlineData(950, 1040)]
    [InlineData(1280, 720)]
    public Task SaveFooterDoesNotOverlapScrollContent(double width, double height) => TestApp.Run(() =>
    {
        using UiHarness ui = new(width: width, height: height);
        ui.Click(ui.RailEntry("Settings"));
        ScrollViewer scroll = ui.Named<ScrollViewer>("SettingsScroll");
        Border footer = ui.Named<Border>("SaveFooter");
        TextBox lastField = ui.Named<TextBox>("MediaExtensionsBox");

        scroll.Offset = scroll.Offset.WithY(scroll.Extent.Height - scroll.Viewport.Height);
        ui.Settle();

        footer.Bounds.Top.Should().BeGreaterThanOrEqualTo(scroll.Bounds.Bottom - 0.5);
        scroll.Extent.Height.Should().BeGreaterThan(scroll.Viewport.Height);
        double lastFieldBottom = lastField.TranslatePoint(new Point(0, lastField.Bounds.Height), ui.Window)!.Value.Y;
        double footerTop = footer.TranslatePoint(new Point(0, 0), ui.Window)!.Value.Y;
        lastFieldBottom.Should().BeLessThanOrEqualTo(footerTop + 0.5, "the last field must be visible above the footer once scrolled to the end");
    });
}
