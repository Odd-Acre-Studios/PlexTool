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
    [InlineData("Rename", "Apply selected")]
    [InlineData("Cleanup", "Delete")]
    [InlineData("Tools", "Test SSH")]
    [InlineData("Settings", "Save settings")]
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

    [Fact]
    public Task ToolsOpensTheFolderOfThisCopy() => TestApp.Run(() =>
    {
        using UiHarness ui = new();
        ui.Click(ui.RailEntry("Tools"));
        ui.Click(ui.All<Button>().Single(button => button.Content is "Open config folder"));

        ui.Shell.Opened.Should().Equal(@"C:\Nowhere");
    });

    /// <summary>The page saves everything it shows at once, and must leave alone what it doesn't show.</summary>
    [Fact]
    public Task SavingTheSettingsPageKeepsTheWindowAndTheSkippedUpdate() => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: """{ "window": { "x": 40, "y": 50, "width": 1000, "height": 700 }, "skippedUpdateVersion": "0.1.2", "sshHost": "old.example.com" }""");
        ui.Click(ui.RailEntry("Settings"));
        TextBox host = ui.All<TextBox>().First(box => box.Text == "old.example.com");
        ui.Click(host);
        ui.Press(PhysicalKey.A, RawInputModifiers.Control);
        ui.Type("new.example.com");
        ui.Click(ui.All<Button>().Single(button => button.Content is "Save settings"));

        ui.Host.Settings.Current.SshHost.Should().Be("new.example.com");
        ui.Host.Settings.Current.SkippedUpdateVersion.Should().Be("0.1.2");
        ui.Host.Settings.Current.Window!.X.Should().Be(40);
        ui.SettingsFile.Text.Should().Contain("new.example.com", "the page says it is saved");
    });

    [Fact]
    public Task EverythingOnImportHasATooltipAndAName() => TestApp.Run(() =>
    {
        using UiHarness ui = new(settings: PretendWorld.SetUp);
        List<Control> usable = [.. ui.All<Control>().Where(control => control is Button or TextBox or NumericUpDown or CheckBox
            && control.IsEffectivelyVisible && control.TemplatedParent is null)];

        usable.Should().HaveCountGreaterThan(8);
        usable.Where(control => ToolTip.GetTip(control) is not string { Length: > 0 }).Should().BeEmpty();
        usable.Where(control => AutomationProperties.GetName(control) is null or "" && control is not ContentControl { Content: string }).Should().BeEmpty();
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
