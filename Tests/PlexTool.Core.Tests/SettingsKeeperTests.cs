using Microsoft.Extensions.Time.Testing;
using PlexTool.Core.Naming;
using PlexTool.Core.Settings;

namespace PlexTool.Core.Tests;

public sealed class SettingsKeeperTests
{
    private readonly FakeTimeProvider _time = new();

    [Fact]
    public void ChangesAreSavedOnceAfterAMoment()
    {
        CountingFile file = new();
        using SettingsKeeper<AppSettings> keeper = new(file, _time);
        keeper.Change(settings => settings with { SshHost = "a.example.com" });
        _time.Advance(TimeSpan.FromMilliseconds(300));
        keeper.Change(settings => settings with { SshPort = 23 });
        _time.Advance(TimeSpan.FromMilliseconds(300));
        file.Writes.Should().Be(0);

        _time.Advance(TimeSpan.FromMilliseconds(100));
        file.Writes.Should().Be(1);
        file.Text.Should().Contain("\"version\": 1").And.Contain("\"sshPort\": 23").And.Contain("\"sshHost\": \"a.example.com\"");
    }

    [Fact]
    public void QuittingSavesWhatIsLeft()
    {
        CountingFile file = new();
        SettingsKeeper<AppSettings> keeper = new(file, _time);
        keeper.Change(settings => settings with { SshHost = "a.example.com" });
        keeper.Dispose();

        new SettingsKeeper<AppSettings>(file, _time).Current.SshHost.Should().Be("a.example.com");
    }

    /// <summary>People edit the file by hand, and an older version of an app may have written its names another way.</summary>
    [Fact]
    public void NamesAreReadInAnyCase()
    {
        using SettingsKeeper<AppSettings> keeper = new(new CountingFile { Text = "{ \"SshHost\": \"a.example.com\", \"NAMINGSCHEME\": \"ScriptLegacy\" }" }, _time);

        keeper.Current.SshHost.Should().Be("a.example.com");
        keeper.Current.NamingScheme.Should().Be(NamingScheme.ScriptLegacy);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("{ \"version\": 99 }")]
    public void AFileThatCannotBeUsedIsSetAsideAndReported(string text)
    {
        CountingFile file = new() { Text = text };
        using SettingsKeeper<AppSettings> keeper = new(file, _time);

        keeper.Current.Should().Be(new AppSettings());
        keeper.Problem!.KeptAs.Should().Be("aside");
    }

    [Fact]
    public void AFileThatCannotBeMovedIsNeverWrittenOver()
    {
        CountingFile file = new() { Text = "{ not json", AsideName = null };
        using (SettingsKeeper<AppSettings> keeper = new(file, _time))
            keeper.Change(settings => settings with { SshHost = "a.example.com" });

        file.Text.Should().Be("{ not json");
    }

    [Fact]
    public void AFailedSaveIsReportedAndTriedAgain()
    {
        CountingFile file = new() { Failure = new IOException("full") };
        int failures = 0;
        SettingsKeeper<AppSettings> keeper = new(file, _time);
        keeper.SaveFailed += _ => failures++;
        keeper.Change(settings => settings with { SshHost = "a.example.com" });
        _time.Advance(SettingsKeeper<AppSettings>.SaveAfter);
        failures.Should().Be(1);

        file.Failure = null;
        keeper.Dispose();
        file.Text.Should().Contain("\"sshHost\": \"a.example.com\"");
    }

    [Fact]
    public void HandEditedFilesMayHaveCommentsAndValuesOutOfRange()
    {
        CountingFile file = new() { Text = "{ // mine\n \"sshHost\": \"a.example.com\", \"window\": { \"width\": -5, \"height\": 0 }, }" };
        using SettingsKeeper<AppSettings> keeper = new(file, _time);

        keeper.Problem.Should().BeNull();
        keeper.Current.SshHost.Should().Be("a.example.com");
        keeper.Current.Window.Should().BeNull();
    }

    private sealed class CountingFile : ISettingsFile
    {
        public string? Text { get; set; }
        public string? AsideName { get; init; } = "aside";
        public Exception? Failure { get; set; }
        public int Writes { get; private set; }

        public string? Read() => Text;

        public void Write(string text)
        {
            if (Failure is not null)
                throw Failure;
            Writes++;
            Text = text;
        }

        public string? SetAside() => AsideName;
    }
}
