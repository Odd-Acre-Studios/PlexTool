using PlexTool.Core;
using PlexTool.Core.Settings;

namespace PlexTool.Platform.Tests;

public sealed class EarlierDataTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("PlexTool.Tests-").FullName;

    private (string Earlier, string Now) Secrets => (Path.Combine(_folder, "secrets.dat"), Path.Combine(_folder, "App", "secrets.dat"));
    private (string Earlier, string Now) Settings => (Path.Combine(_folder, "settings.json"), Path.Combine(_folder, "App", "settings.json"));

    public EarlierDataTests()
    {
        File.WriteAllText(Secrets.Earlier, "old secrets");
        File.WriteAllText(Settings.Earlier, "old settings");
    }

    [Theory]
    [InlineData(Copy.Installed)]
    [InlineData(Copy.Portable)]
    public void TheFirstStartTakesACopyAndLeavesTheOldFiles(Copy copy)
    {
        EarlierData.BringAlong(copy, Secrets, Settings);

        File.ReadAllText(Secrets.Now).Should().Be("old secrets");
        File.ReadAllText(Settings.Now).Should().Be("old settings");
        File.ReadAllText(Secrets.Earlier).Should().Be("old secrets");
        File.ReadAllText(Settings.Earlier).Should().Be("old settings");
        Directory.GetFiles(Path.Combine(_folder, "App")).Should().HaveCount(2);
    }

    [Theory]
    [InlineData(Copy.Dev)]
    [InlineData(Copy.Demo)]
    public void OtherCopiesTakeNothing(Copy copy)
    {
        EarlierData.BringAlong(copy, Secrets, Settings);

        Directory.Exists(Path.Combine(_folder, "App")).Should().BeFalse();
    }

    [Fact]
    public void LaterStartsChangeNothing()
    {
        EarlierData.BringAlong(Copy.Installed, Secrets, Settings);
        File.WriteAllText(Settings.Now, "new settings");
        File.Delete(Secrets.Now);
        EarlierData.BringAlong(Copy.Installed, Secrets, Settings);

        File.ReadAllText(Settings.Now).Should().Be("new settings");
        File.Exists(Secrets.Now).Should().BeFalse("they were removed on purpose");
    }

    [Fact]
    public void WhatCouldNotBeCopiedIsTriedAgainAtTheNextStart()
    {
        using (new FileStream(Secrets.Earlier, FileMode.Open, FileAccess.Read, FileShare.None))
            FluentActions.Invoking(() => EarlierData.BringAlong(Copy.Installed, Secrets, Settings)).Should().Throw<IOException>();
        File.Exists(Settings.Now).Should().BeFalse();

        EarlierData.BringAlong(Copy.Installed, Secrets, Settings);
        File.ReadAllText(Secrets.Now).Should().Be("old secrets");
        File.ReadAllText(Settings.Now).Should().Be("old settings");
    }

    /// <summary>Anything saved now would count as "done" at the next start, and the earlier data would be forgotten.</summary>
    [Fact]
    public void AfterAFailureNothingIsSaved()
    {
        SettingsKeeper<AppSettings> keeper = new(new HeldBackFile(new IOException("It is in use.")), TimeProvider.System);
        bool failed = false;
        keeper.SaveFailed += _ => failed = true;
        keeper.Problem.Should().Be(new SettingsProblem("It is in use.", null));
        keeper.Change(settings => settings with { SkippedUpdateVersion = "1.0.0" });
        keeper.Dispose();

        failed.Should().BeFalse();
    }

    [Fact]
    public void WithNothingToBringNothingHappens()
    {
        File.Delete(Secrets.Earlier);
        File.Delete(Settings.Earlier);
        EarlierData.BringAlong(Copy.Installed, Secrets, Settings);

        Directory.Exists(Path.Combine(_folder, "App")).Should().BeFalse();
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
