using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Threading;
using PlexTool.App.Services;
using PlexTool.Core;
using PlexTool.Core.Naming;
using PlexTool.Core.Settings;
using PlexTool.Core.Updates;
using PlexTool.Platform;

namespace PlexTool.App.Tests;

/// <summary>
/// What someone with 0.1.3 finds after the update: the real files in a folder of the test's own. The settings were written by the released code;
/// the secrets are encrypted here the way it did, because Windows ties them to the user who wrote them.
/// </summary>
public sealed class EarlierVersionTests : IDisposable
{
    private const string OldSecrets = """{"SshPassword":"pretend-password","SshKeyPassphrase":"pretend-passphrase","PlexToken":"pretend-token"}""";

    private readonly string _folder = Directory.CreateTempSubdirectory("PlexTool.Tests-").FullName;

    private string OldSettingsPath => Path.Combine(_folder, "settings.json");
    private string OldSecretsPath => Path.Combine(_folder, "secrets.dat");
    private AppPaths Now => new(Path.Combine(_folder, "App"));

    public EarlierVersionTests()
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Data", "settings-0.1.3.json"), OldSettingsPath);
        File.WriteAllBytes(OldSecretsPath, ProtectedData.Protect(Encoding.UTF8.GetBytes(OldSecrets), Encoding.UTF8.GetBytes("PlexTool.Secrets.v1"), DataProtectionScope.CurrentUser));
    }

    [Theory]
    [InlineData(Copy.Installed)]
    [InlineData(Copy.Portable)]
    public void EverySettingAndTheSignInComeAlong(Copy copy)
    {
        using AppHost host = Start(copy);

        host.Settings.Problem.Should().BeNull();
        host.Secrets.Problem.Should().BeNull();
        host.Settings.Current.Should().BeEquivalentTo(new AppSettings
        {
            SshHost = "files.example.com",
            SshPort = 2222,
            SshUsername = "media",
            SshAuthMethod = SshAuthMethod.Password,
            SshPrivateKeyPath = @"C:\Keys\id_ed25519",
            SshHostKeyFingerprint = "SHA256:cHJldGVuZC1ob3N0LWtleS1mb3ItdGVzdHMtb25seSE",
            RemoteMoviesPath = "/srv/media/movies",
            RemoteShowsPath = "/srv/media/shows",
            PlexStorageIsSeparate = true,
            StoragePathPrefix = "/srv/media",
            PlexMountPrefix = "/mnt/media",
            PlexBaseUrl = "http://plex.example.com:32400",
            PlexMoviesSectionId = "3",
            PlexShowsSectionId = "7",
            StagingPath = "/srv/media/downloads",
            NamingScheme = NamingScheme.ScriptLegacy,
            CleanupMinAgeMinutes = 15,
            CleanupExclusions = ["@eaDir", ".st*"],
            CleanupPruneParents = false,
            MediaExtensions = [".mkv", ".srt"],
            SkippedUpdateVersion = "0.1.2",
        });
        (host.Secrets.Current == new Secrets { SshPassword = "pretend-password", SshKeyPassphrase = "pretend-passphrase", PlexToken = "pretend-token" }).Should().BeTrue();
    }

    [Fact]
    public void TheyAreStillThereAfterAChangeAndARestartAndTheOldFilesStay()
    {
        byte[] oldSettings = File.ReadAllBytes(OldSettingsPath);
        byte[] oldSecrets = File.ReadAllBytes(OldSecretsPath);
        using (AppHost host = Start(Copy.Installed))
        {
            host.Settings.Change(settings => settings with { SshPort = 22 });
            host.Secrets.Change(secrets => secrets with { PlexToken = "another-pretend-token" });
        }

        using (AppHost again = Start(Copy.Installed))
        {
            again.Settings.Current.SshPort.Should().Be(22);
            again.Settings.Current.StagingPath.Should().Be("/srv/media/downloads");
            (again.Secrets.Current.PlexToken == "another-pretend-token" && again.Secrets.Current.SshPassword == "pretend-password").Should().BeTrue();
        }
        File.ReadAllBytes(OldSettingsPath).Should().Equal(oldSettings);
        File.ReadAllBytes(OldSecretsPath).Should().Equal(oldSecrets);
    }

    /// <summary>Otherwise one bad start would make the app forget the old files for good.</summary>
    [Fact]
    public void WhenTheOldFilesAreInUseNothingIsSavedAndTheNextStartHasThem()
    {
        using (new FileStream(OldSecretsPath, FileMode.Open, FileAccess.Read, FileShare.None))
        using (AppHost host = Start(Copy.Installed))
        {
            host.Settings.Problem!.KeptAs.Should().BeNull();
            host.Settings.Change(settings => settings with { SshHost = "new.example.com" });
        }
        File.Exists(Now.Settings).Should().BeFalse();

        using AppHost again = Start(Copy.Installed);
        again.Settings.Current.SshHost.Should().Be("files.example.com");
        (again.Secrets.Current.PlexToken == "pretend-token").Should().BeTrue();
    }

    [Fact]
    public void ADevCopyStartsWithoutThem()
    {
        using AppHost host = Start(Copy.Dev);

        host.Settings.Current.SshHost.Should().BeEmpty();
        File.Exists(OldSettingsPath).Should().BeTrue();
    }

    [Fact]
    public async Task TheVersionThatWasSkippedStaysSkipped()
    {
        Updater updater = new() { Offered = "0.1.2" };
        using AppHost host = Start(Copy.Installed, updater);
        await host.Updates.CheckAsync();
        host.Updates.State.Status.Should().Be(UpdateStatus.Skipped);

        updater.Offered = "0.1.4";
        await host.Updates.CheckAsync();
        host.Updates.State.Should().Be(new UpdateState(UpdateStatus.Ready, "0.1.4"));
    }

    /// <summary>Damaged files are kept under another name, and the message and the log don't tell what was in them.</summary>
    [Fact]
    public Task DamagedFilesAreKeptAndToldAbout() => TestApp.Run(() =>
    {
        File.WriteAllText(OldSettingsPath, "{ \"sshHost\": \"private.example.com");
        File.WriteAllText(OldSecretsPath, "pretend-token that isn't encrypted");
        using (RunningApp app = new(Start(Copy.Installed)))
        {
            app.Window.Show();
            Dispatcher.UIThread.RunJobs();
            string told = string.Join("\n", app.Model.Messages.Shown.Select(message => message.Text));
            told.Should().Contain("settings.json.unreadable-").And.Contain("secrets.dat.unreadable-").And.NotContain("private.example.com").And.NotContain("pretend-token");
            app.Window.Close();
        }

        Directory.GetFiles(Now.Root, "secrets.dat.unreadable-*").Should().ContainSingle(file => File.ReadAllText(file).StartsWith("pretend-token"));
        Directory.GetFiles(Now.Root, "settings.json.unreadable-*").Should().ContainSingle();
        File.ReadAllText(Path.Combine(Now.Logs, "plextool.log")).Should().Contain("Secrets:").And.NotContain("pretend-token").And.NotContain("private.example.com");
    });

    /// <summary>The names an older version wrote are kept, and nothing readable reaches the disk.</summary>
    [Fact]
    public void SecretsStayEncryptedUnderTheirOldNames()
    {
        using (AppHost host = Start(Copy.Installed))
            host.Secrets.Change(secrets => secrets with { PlexToken = "another-pretend-token" });

        byte[] written = File.ReadAllBytes(Path.Combine(Now.Root, "secrets.dat"));
        Encoding.UTF8.GetString(written).Should().NotContain("pretend");
        byte[] plain = ProtectedData.Unprotect(written, Encoding.UTF8.GetBytes("PlexTool.Secrets.v1"), DataProtectionScope.CurrentUser);
        using JsonDocument json = JsonDocument.Parse(plain);
        json.RootElement.GetProperty("PlexToken").GetString().Should().Be("another-pretend-token");
        File.ReadAllText(Now.Settings).Should().NotContain("pretend-");
        new Secrets { PlexToken = "pretend-token" }.ToString().Should().Be("Secrets");
    }

    private AppHost Start(Copy copy, IUpdater? updater = null) => AppHost.CreateReal(copy, Now, updater ?? new NoUpdater(), _folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private sealed class Updater : IUpdater
    {
        public bool IsInstalled => true;
        public string? Offered { get; set; }

        public Task<string?> CheckAsync(CancellationToken cancellationToken) => Task.FromResult(Offered);

        public Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken) => Task.CompletedTask;

        public void InstallAfterExit(bool restart)
        {
        }
    }
}
