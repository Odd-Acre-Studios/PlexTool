using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using PlexTool.App.Screens;

namespace PlexTool.App.Tests;

public sealed class WindowTests
{
    [Fact]
    public Task TheTitleSaysWhichCopyItIsAndNeverTheVersion() => TestApp.Run(() =>
    {
        using UiHarness dev = new();
        using UiHarness demo = new(demo: true);

        dev.Window.Title.Should().Be("PlexTool (dev)");
        demo.Window.Title.Should().Be("PlexTool (demo)");
    });

    [Fact]
    public Task SettingsIsAtTheBottomWithTheVersionRightAboveIt() => TestApp.Run(() =>
    {
        using UiHarness ui = new();
        double version = Top(ui, ui.Named<Button>("Version"));
        double settings = Top(ui, ui.RailEntry("Settings"));

        Top(ui, ui.RailEntry("Tools")).Should().BeLessThan(version);
        version.Should().BeLessThan(settings);
        settings.Should().BeGreaterThan(ui.Window.ClientSize.Height - 80);
    });

    [Fact]
    public Task ClickingTheVersionOpensGitHub() => TestApp.Run(() =>
    {
        using UiHarness ui = new();
        ui.Click(ui.Named<Button>("Version"));

        ui.Shell.Opened.Should().Equal("https://github.com/Odd-Acre-Studios/PlexTool");
    });

    /// <summary>Every page of the old window is still there, one click away.</summary>
    [Theory]
    [InlineData("Import", "Load")]
    [InlineData("Rename", "Rename")]
    [InlineData("Cleanup", "Delete")]
    [InlineData("Tools", "Scan")]
    [InlineData("Settings", "Test connection")]
    public Task TheRailOpensEveryPageAndShowsWhereYouAre(string page, string button) => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        ui.Click(ui.RailEntry("Tools"));
        ui.Click(ui.RailEntry(page));

        ui.RailEntry(page).Classes.Should().Contain("on");
        ui.All<Button>().Count(entry => entry.Classes.Contains("page") && entry.Classes.Contains("on")).Should().Be(1);
        ui.All<Button>().Should().Contain(found => found.IsEffectivelyVisible && found.Content is string && ((string)found.Content).StartsWith(button));
    });

    [Fact]
    public Task ControlCommaOpensSettings() => TestApp.Run(() =>
    {
        using UiHarness ui = new();
        ui.Press(PhysicalKey.Comma, RawInputModifiers.Control);

        ui.RailEntry("Settings").Classes.Should().Contain("on");
    });

    /// <summary>A scan of a whole library, from any page, with the answer on that page.</summary>
    [Theory]
    [InlineData(PhysicalKey.M, "3")]
    [InlineData(PhysicalKey.T, "7")]
    public Task TheScanKeysWorkOnEveryPage(PhysicalKey key, string section) => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        ui.Press(key, RawInputModifiers.Control);

        ui.World.Plex.Scans.Should().Equal((section, null));
        ui.Messages.Should().Equal("Plex library scan triggered.");
    });

    [Theory]
    [InlineData("Tools", "OpenFolder", @"C:\Nowhere")]
    [InlineData("Settings", "OpenSettingsFolder", @"C:\Nowhere")]
    [InlineData("Settings", "OpenLogs", @"C:\Nowhere\logs")]
    public Task TheFolderButtonsOpenThisCopysFoldersAndTheDemoHasNone(string page, string button, string folder) => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness().Open(page);
        ui.ClickOn(button);
        ui.Shell.Opened.Should().Equal(folder);

        using UiHarness demo = new UiHarness(demo: true).Open(page);
        demo.Named<Button>(button).IsEffectivelyEnabled.Should().BeFalse();
    });

    [Theory]
    [InlineData("Import")]
    [InlineData("Rename")]
    [InlineData("Cleanup")]
    [InlineData("Tools")]
    [InlineData("Settings")]
    public Task EverythingAPersonCanUseHasATooltipAndAName(string page) => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: PretendWorld.SetUp).Open(page);
        List<Control> usable = [.. ui.All<Control>().Where(control => control is Button or TextBox or NumericUpDown or CheckBox or ComboBox or ToggleSwitch
            && control.IsEffectivelyVisible && control.TemplatedParent is null)];

        usable.Should().HaveCountGreaterThan(8);
        usable.Where(control => ToolTip.GetTip(control) is not string { Length: > 0 }).Should().BeEmpty();
        usable.Where(control => AutomationProperties.GetName(control) is null or "" && control is not ContentControl { Content: string }).Should().BeEmpty();
    });

    /// <summary>Fluent draws the hint of a list with nothing chosen at half strength, and dimmer still while the list can't be used.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task TheHintInAListWithNothingChosenIsDrawnAtFullStrength(bool enabled) => TestApp.Run(() =>
    {
        using UiHarness ui = new();
        ui.Window.Content = new ComboBox { PlaceholderText = "Nothing chosen", IsEnabled = enabled };
        ui.Settle();
        TextBlock hint = ui.All<TextBlock>().Single(text => text.Text == "Nothing chosen");

        hint.GetSelfAndVisualAncestors().Select(visual => visual.Opacity).Should().OnlyContain(opacity => opacity == 1);
        ((ISolidColorBrush)hint.Foreground!).Opacity.Should().Be(1);
    });

    /// <summary>Fluent's own disabled fields are light gray, which glares on this dark page.</summary>
    [Fact]
    public Task FieldsThatCannotBeUsedStayDark() => TestApp.Run(() =>
    {
        using UiHarness ui = new();
        StackPanel fields = new()
        {
            IsEnabled = false,
            Children = { new TextBox { Text = "Text" }, new NumericUpDown { Value = 1 }, new ComboBox(), new CheckBox { IsChecked = true }, new CheckBox() },
        };
        ui.Window.Content = fields;
        ui.Settle();

        IEnumerable<IBrush?> surfaces = fields.GetVisualDescendants().Where(visual => visual.IsEffectivelyVisible).Select(visual => visual switch
        {
            Border border => border.Background,
            ContentPresenter presenter => presenter.Background,
            _ => null,
        });
        surfaces.OfType<ISolidColorBrush>().Where(brush => brush.Color.A * brush.Opacity * brush.Color.G / 255 > 64).Select(brush => brush.Color).Should().BeEmpty();
    });

    [Fact]
    public Task TitlesUseTheFontThatShipsWithTheApp() => TestApp.Run(() =>
    {
        using UiHarness ui = new();
        TextBlock title = ui.All<TextBlock>().Single(text => text.Classes.Contains("title"));
        FontManager.Current.TryGetGlyphTypeface(new Typeface(title.FontFamily, weight: FontWeight.Medium), out GlyphTypeface? font).Should().BeTrue();

        font!.FamilyName.Should().StartWith("Space Grotesk");
    });

    [Fact]
    public void OnlyTheThemeFileHasColorValues()
    {
        string app = Path.Combine(RepositoryRoot(), "Src", "PlexTool.App");
        IEnumerable<string> withColors = Directory.EnumerateFiles(app, "*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".axaml" or ".cs" && !file.Contains(@"\obj\") && !file.Contains(@"\bin\"))
            .Where(file => Regex.IsMatch(File.ReadAllText(file), "#[0-9A-Fa-f]{6}\\b"))
            .Select(file => Path.GetFileName(file));

        withColors.Should().Equal("Darkroom.axaml");
    }

    private static double Top(UiHarness ui, Control control) => control.TranslatePoint(new Point(0, 0), ui.Window)!.Value.Y;

    private static string RepositoryRoot()
    {
        DirectoryInfo? folder = new(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "PlexTool.slnx")))
            folder = folder.Parent;
        return folder?.FullName ?? throw new InvalidOperationException("The repository wasn't found above " + AppContext.BaseDirectory);
    }
}
