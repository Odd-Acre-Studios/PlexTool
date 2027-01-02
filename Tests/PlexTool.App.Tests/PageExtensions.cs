using Avalonia.Controls;
using Avalonia.Input;
using PlexTool.App.Screens;
using PlexTool.App.ViewModels;

namespace PlexTool.App.Tests;

/// <summary>What the tests of the pages do again and again.</summary>
internal static class PageExtensions
{
    public static RenameViewModel Rename(this UiHarness ui) => ui.Model.Pages.OfType<RenameViewModel>().Single();

    public static CleanupViewModel Cleanup(this UiHarness ui) => ui.Model.Pages.OfType<CleanupViewModel>().Single();

    public static UiHarness Open(this UiHarness ui, string page)
    {
        ui.Click(ui.RailEntry(page));
        return ui;
    }

    /// <summary>Scrolls to the control, if it has to, and clicks it.</summary>
    public static void ClickOn(this UiHarness ui, string name)
    {
        Control control = ui.Named<Control>(name);
        control.BringIntoView();
        ui.Settle();
        ui.Click(control);
    }

    /// <summary>Clicks a button whose work goes on in the background, and waits until it is done.</summary>
    public static void Work(this UiHarness ui, string name, Func<bool> isIdle)
    {
        ui.ClickOn(name);
        PretendWorld.WaitFor(ui, isIdle);
    }

    /// <summary>Replaces what is in a box, as a person does: click, select all, type.</summary>
    public static void Fill(this UiHarness ui, string name, string text)
    {
        ui.ClickOn(name);
        ui.Press(PhysicalKey.A, RawInputModifiers.Control);
        ui.Press(PhysicalKey.Delete);
        ui.Type(text);
    }
}
