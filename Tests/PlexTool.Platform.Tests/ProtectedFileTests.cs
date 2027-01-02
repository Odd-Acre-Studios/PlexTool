using System.Text;
using Microsoft.Extensions.Time.Testing;
using PlexTool.Core;
using PlexTool.Core.Settings;

namespace PlexTool.Platform.Tests;

public sealed class ProtectedFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("PlexTool.Tests-").FullName;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));

    private string SecretsPath => Path.Combine(_folder, "secrets.dat");

    [Fact]
    public void WhatIsWrittenComesBackAndCannotBeReadOnDisk()
    {
        ProtectedFile file = new(SecretsPath, "test", _time);
        file.Read().Should().BeNull();
        file.Write("pretend-token");

        file.Read().Should().Be("pretend-token");
        Encoding.UTF8.GetString(File.ReadAllBytes(SecretsPath)).Should().NotContain("pretend-token");
        Encoding.Unicode.GetString(File.ReadAllBytes(SecretsPath)).Should().NotContain("pretend-token");
    }

    [Theory]
    [InlineData("damaged")]
    [InlineData("for another purpose")]
    public void AFileThatCannotBeDecryptedIsKeptAndReported(string how)
    {
        if (how == "damaged")
            File.WriteAllText(SecretsPath, "damaged");
        else
            new ProtectedFile(SecretsPath, "something else", _time).Write("{}");
        byte[] before = File.ReadAllBytes(SecretsPath);
        using SettingsKeeper<AppSettings> keeper = new(new ProtectedFile(SecretsPath, "test", _time), _time);

        keeper.Problem!.KeptAs.Should().Be("secrets.dat.unreadable-20270101T120000Z");
        File.ReadAllBytes(Path.Combine(_folder, keeper.Problem.KeptAs!)).Should().Equal(before);
    }

    [Fact]
    public void OnlyAPortableCopyHasAFileForEachPcAndUser()
    {
        ProtectedFile.NameFor(Copy.Installed, "DESK", "sam").Should().Be("secrets.dat");
        string here = ProtectedFile.NameFor(Copy.Portable, "DESK", "sam");

        here.Should().MatchRegex("^secrets-[0-9A-F]{8}\\.dat$").And.Be(ProtectedFile.NameFor(Copy.Portable, "desk", "Sam"));
        ProtectedFile.NameFor(Copy.Portable, "LAPTOP", "sam").Should().NotBe(here);
        ProtectedFile.NameFor(Copy.Portable, "DESK", "kim").Should().NotBe(here);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
