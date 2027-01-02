namespace PlexTool.Platform.Tests;

public sealed class UpdaterTests
{
    [Fact]
    public void ACopyRunFromABuildFolderIsNotInstalled() =>
        new VelopackUpdater("https://github.com/Odd-Acre-Studios/PlexTool").IsInstalled.Should().BeFalse();

    [Fact]
    public void ACopyBuiltWithoutAnAddressRunsWithoutUpdates() => new VelopackUpdater("").IsInstalled.Should().BeFalse();
}
