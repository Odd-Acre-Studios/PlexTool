using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using PlexTool.App.Screens;
using PlexTool.Core.Naming;
using PlexTool.Core.Settings;

namespace PlexTool.App.Tests;

public sealed class SettingsPageTests
{
    /// <summary>Every box, one after the other, and what the file says a second later.</summary>
    [Theory]
    [InlineData("SshHost", " new.example.com ", "sshHost", "new.example.com")]
    [InlineData("SshUsername", "someone", "sshUsername", "someone")]
    [InlineData("SshPrivateKeyPath", @"D:\Keys\id", "sshPrivateKeyPath", @"D:\\Keys\\id")]
    [InlineData("RemoteMoviesPath", "/data/films/", "remoteMoviesPath", "/data/films/")]
    [InlineData("RemoteShowsPath", "/data/series", "remoteShowsPath", "/data/series")]
    [InlineData("StagingPath", "/data/new", "stagingPath", "/data/new")]
    [InlineData("PlexBaseUrl", "http://192.0.2.9:32400", "plexBaseUrl", "http://192.0.2.9:32400")]
    [InlineData("StoragePathPrefix", "/data", "storagePathPrefix", "/data")]
    [InlineData("PlexMountPrefix", "/mnt/data", "plexMountPrefix", "/mnt/data")]
    public Task WhatIsTypedIsSavedAtOnce(string box, string typed, string key, string saved) => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: PretendWorld.SetUp.Replace("\"version\": 1,", "\"version\": 1, \"plexStorageIsSeparate\": true,", StringComparison.Ordinal)).Open("Settings");
        ui.Fill(box, typed);
        ui.Time.Advance(TimeSpan.FromSeconds(1));

        ui.SettingsFile.Text.Should().Contain($"\"{key}\": \"{saved}\"");
    });

    [Fact]
    public Task TheSwitchesAndListsAreSavedAtOnce() => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: PretendWorld.SetUp).Open("Settings");
        AppSettings before = ui.Host.Settings.Current;
        ui.ClickOn("Separate");
        ui.ClickOn("CleanupPrune");
        ui.ClickOn("Naming");
        ui.Press(PhysicalKey.ArrowDown);
        ui.Press(PhysicalKey.Enter);
        ui.Fill("MediaExtensionsBox", "MKV, .mp4;mkv  srt .");
        ui.Fill("CleanupMinAge", "15");
        ui.Press(PhysicalKey.Tab);
        AppSettings now = ui.Host.Settings.Current;

        now.PlexStorageIsSeparate.Should().Be(!before.PlexStorageIsSeparate);
        now.CleanupPruneParents.Should().Be(!before.CleanupPruneParents);
        now.NamingScheme.Should().Be(Enum.GetValues<NamingScheme>()[1]);
        now.MediaExtensions.Should().Equal(".mkv", ".mp4", ".srt");
        now.CleanupMinAgeMinutes.Should().Be(15);
    });

    /// <summary>The page must leave alone what it doesn't show.</summary>
    [Fact]
    public Task AChangeKeepsTheWindowTheSkippedUpdateAndTheLibraries() => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: """{ "window": { "x": 40, "y": 50, "width": 1000, "height": 700 }, "skippedUpdateVersion": "0.1.2", "sshHost": "old.example.com", "plexMoviesSectionId": "3" }""").Open("Settings");
        ui.Fill("SshHost", "new.example.com");

        ui.Host.Settings.Current.SshHost.Should().Be("new.example.com");
        ui.Host.Settings.Current.SkippedUpdateVersion.Should().Be("0.1.2");
        ui.Host.Settings.Current.Window!.X.Should().Be(40);
        ui.Host.Settings.Current.PlexMoviesSectionId.Should().Be("3");
    });

    [Fact]
    public Task OpeningThePageWritesNothing() => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: PretendWorld.SetUp).Open("Settings");
        ui.Time.Advance(TimeSpan.FromSeconds(1));

        ui.SettingsFile.Text.Should().Be(PretendWorld.SetUp);
    });

    [Fact]
    public Task SecretsGoOnlyToTheEncryptedFileAndAreShownAsDots() => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: PretendWorld.SetUp).Open("Settings");
        ui.Fill("SshKeyPassphrase", "pass-phrase-1");
        ui.Fill("PlexToken", "token-2");
        ui.ClickOn("SignIn");
        ui.Press(PhysicalKey.ArrowDown);
        ui.Press(PhysicalKey.Enter);
        ui.Fill("SshPassword", "password-3");

        ui.Host.Secrets.Current.Should().Be(new Secrets { SshKeyPassphrase = "pass-phrase-1", PlexToken = "token-2", SshPassword = "password-3" });
        ui.Time.Advance(TimeSpan.FromSeconds(1));
        string elsewhere = ui.SettingsFile.Text + string.Join("\n", ui.Log.Lines);
        elsewhere.Should().NotContainAny("pass-phrase-1", "token-2", "password-3");
        ui.Named<TextBox>("PlexToken").PasswordChar.Should().NotBe('\0');
        ui.Named<TextBox>("PlexToken").RevealPassword.Should().BeFalse();
        ui.ClickOn("ShowSecrets");
        ui.Named<TextBox>("PlexToken").RevealPassword.Should().BeTrue();
    });

    [Fact]
    public Task TheServersKeyIsRememberedByTheFirstTestAndCanBeForgotten() => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: PretendWorld.SetUp).Open("Settings");
        ui.Named<Button>("ForgetHostKey").IsEffectivelyEnabled.Should().BeFalse();
        Work(ui, "TestServer");
        ui.Host.Settings.Current.SshHostKeyFingerprint.Should().Be(ui.World.Server.TestResult.LearnedFingerprint);

        ui.World.Server.TestResult = ui.World.Server.TestResult with { LearnedFingerprint = "SHA256:another" };
        Work(ui, "TestServer");
        ui.Host.Settings.Current.SshHostKeyFingerprint.Should().NotBe("SHA256:another", "only a person may replace a known key");

        ui.ClickOn("ForgetHostKey");
        ui.Host.Settings.Current.SshHostKeyFingerprint.Should().BeNull();
    });

    [Fact]
    public Task AFailedTestRemembersNoKey() => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: PretendWorld.SetUp).Open("Settings");
        ui.World.Server.TestResult = ui.World.Server.TestResult with { Ok = false, Message = "Refused." };
        Work(ui, "TestServer");

        ui.Host.Settings.Current.SshHostKeyFingerprint.Should().BeNull();
        ui.Messages.Should().Equal("Refused.");
    });

    [Fact]
    public Task LoadingTheLibrariesPicksTheRightOnesByItself() => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: """{ "plexBaseUrl": "http://plex.example.com:32400" }""").Open("Settings");
        ui.Named<ComboBox>("MoviesLibrary").IsEffectivelyEnabled.Should().BeFalse();
        Work(ui, "LoadLibraries");
        ui.Host.Settings.Current.PlexMoviesSectionId.Should().Be("3");
        ui.Host.Settings.Current.PlexShowsSectionId.Should().Be("7");

        ui.ClickOn("MoviesLibrary");
        ui.Press(PhysicalKey.ArrowDown);
        ui.Press(PhysicalKey.Enter);
        ui.Host.Settings.Current.PlexMoviesSectionId.Should().Be("7");
    });

    [Fact]
    public Task TheTokenHelpOpensAndItsCommandIsCopied() => TestApp.Run(() =>
    {
        using UiHarness ui = new UiHarness(settings: PretendWorld.SetUp).Open("Settings");
        ui.Named<Control>("TokenSteps").IsEffectivelyVisible.Should().BeFalse();
        ui.ClickOn("TokenHelp");
        ui.ClickOn("CopyCommand");

        Task<string?> copied = ui.Window.Clipboard!.TryGetTextAsync();
        PretendWorld.WaitFor(ui, () => copied.IsCompleted);
        copied.Result.Should().StartWith("grep -o 'PlexOnlineToken=").And.Be(ui.Named<TextBox>("TokenCommand").Text);
    });

    private static void Work(UiHarness ui, string button) => ui.Work(button, () => ui.Model.Settings.IsIdle);
}
