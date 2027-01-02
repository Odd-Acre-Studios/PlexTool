using System.Runtime.Versioning;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using PlexTool.App.Services;
using PlexTool.App.ViewModels;
using PlexTool.App.Views;

namespace PlexTool.App.Tests;

/// <summary>A settings or sign-in file that can't be read is kept, never silently replaced by the defaults.</summary>
[SupportedOSPlatform("windows")]
public sealed class DamagedFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("plextool-").FullName;

    private string SettingsPath => Path.Combine(_folder, "settings.json");
    private string SecretsPath => Path.Combine(_folder, "secrets.dat");

    [Theory]
    [InlineData("{ \"sshHost\": \"files.example.com\", \"sshPort\": ")]
    [InlineData("")]
    [InlineData("null")]
    public void Damaged_settings_are_kept_beside_the_new_ones(string damaged)
    {
        File.WriteAllText(SettingsPath, damaged);

        SettingsStore store = new(SettingsPath);
        store.Load().Should().BeEquivalentTo(new AppSettings());
        store.Save(new AppSettings { SshHost = "new.example.com" });

        new SettingsStore(SettingsPath).Load().SshHost.Should().Be("new.example.com");
        Others(SettingsPath).Should().ContainSingle(file => File.ReadAllText(file) == damaged);
    }

    [Fact]
    public void Damaged_secrets_are_kept_beside_the_new_ones()
    {
        byte[] damaged = Encoding.UTF8.GetBytes("not something Windows encrypted");
        File.WriteAllBytes(SecretsPath, damaged);

        SecretStore store = new(SecretsPath);
        store.Load().Should().Be(new Secrets());
        store.Save(new Secrets { PlexToken = "pretend-token" });

        new SecretStore(SecretsPath).Load().PlexToken.Should().Be("pretend-token");
        Others(SecretsPath).Should().ContainSingle(file => File.ReadAllBytes(file).SequenceEqual(damaged));
    }

    [Fact]
    public void A_file_in_use_by_something_else_is_never_written_over()
    {
        File.WriteAllText(SettingsPath, "{ damaged");
        using (new FileStream(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            SettingsStore store = new(SettingsPath);
            store.Load();
            store.Problem.Should().Be(new UnreadableFile((string?)null));
            store.Save(new AppSettings());
        }
        File.ReadAllText(SettingsPath).Should().Be("{ damaged");
    }

    [AvaloniaFact]
    public void The_window_says_what_happened_until_it_is_closed()
    {
        File.WriteAllText(SettingsPath, "{ \"sshHost\": \"private.example.com");
        File.WriteAllText(SecretsPath, "damaged");
        using AppHost host = new(_folder);
        MainWindow window = new() { DataContext = new MainWindowViewModel(host) };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Border bar = window.GetVisualDescendants().OfType<Border>().First(border => border.Name == "NoticeBar");
        string text = bar.GetVisualDescendants().OfType<TextBlock>().First().Text!;
        text.Should().Contain("settings.json.unreadable-").And.Contain("secrets.dat.unreadable-").And.NotContain("private.example.com");

        Button close = bar.GetVisualDescendants().OfType<Button>().Single();
        Point middle = close.TranslatePoint(new Point(close.Bounds.Width / 2, close.Bounds.Height / 2), window)!.Value;
        window.MouseDown(middle, MouseButton.Left);
        window.MouseUp(middle, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        bar.IsVisible.Should().BeFalse();
        window.Close();
    }

    private IEnumerable<string> Others(string path) => Directory.GetFiles(_folder).Where(file => file != path);

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
