using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Microsoft.Extensions.Time.Testing;
using PlexTool.App.Screens;
using PlexTool.App.ViewModels;
using PlexTool.Core;

namespace PlexTool.App.Tests;

/// <summary>The real App on Avalonia's headless platform, drawn by Skia. No window opens.</summary>
public static class TestApp
{
    private static readonly Lazy<HeadlessUnitTestSession> Session = new(() => HeadlessUnitTestSession.StartNew(typeof(TestApp)));

    public static AppBuilder BuildAvaloniaApp() => Stage.BuildAvaloniaApp();

    public static Task Run(Action test) => Session.Value.Dispatch(test, TestContext.Current.CancellationToken);
}

/// <summary>The app on a stage, driven with a mouse, keys and a clock.</summary>
internal sealed class UiHarness(StageSetup setup, FakeTimeProvider time) : Stage(setup, time)
{
    public UiHarness(bool demo = false, double width = 1280, double height = 800, string? settings = null, bool installed = false, bool portable = false, string pc = "DESK")
        : this(new StageSetup(demo ? Copy.Demo : installed ? Copy.Installed : portable ? Copy.Portable : Copy.Dev, width, height, Settings: settings, Pc: pc),
            new FakeTimeProvider(StoppedClock.Moment))
    {
    }

    public FakeTimeProvider Time { get; } = time;

    public void PointAt(Control control)
    {
        Window.MouseMove(Center(control), RawInputModifiers.None);
        Settle();
    }

    public void Click(Control control)
    {
        PointAt(control);
        Window.MouseDown(Center(control), MouseButton.Left, RawInputModifiers.None);
        Window.MouseUp(Center(control), MouseButton.Left, RawInputModifiers.None);
        Settle();
    }

    public void Press(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        Window.KeyPressQwerty(key, modifiers);
        Window.KeyReleaseQwerty(key, modifiers);
        Settle();
    }

    public void Type(string text)
    {
        Window.KeyTextInput(text);
        Settle();
    }

    public Button RailEntry(string title) => All<Button>().Single(button => button.DataContext is PageViewModel page && page.Title == title && button.Classes.Contains("page"));

    /// <summary>What the message bar says, from the top.</summary>
    public IReadOnlyList<string?> Messages => [.. All<Border>().Where(border => border.Classes.Contains("message")).Select(border => ((DockPanel)border.Child!).Children.OfType<TextBlock>().Single().Text)];


    private Point Center(Control control) => control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), Window)!.Value;
}
