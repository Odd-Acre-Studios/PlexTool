namespace PlexTool.Platform.Tests;

public sealed class PlatformTests
{
    [Fact]
    public void DataStaysOutOfTheInstallersFolder()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        AppPaths.ForCurrentUser(dev: false).Root.Should().Be(Path.Combine(roaming, "PlexTool", "App")).And.NotStartWith(local);
        AppPaths.ForCurrentUser(dev: true).Root.Should().Be(Path.Combine(roaming, "PlexTool", "Dev"));
    }

    [Theory]
    [InlineData("https://github.com/Odd-Acre-Studios/PlexTool", true)]
    [InlineData("https://cli.github.com/", true)]
    [InlineData("http://cli.github.com/", false)]
    [InlineData("http://github.com/Odd-Acre-Studios", false)]
    [InlineData("https://github.com.example.com/", false)]
    [InlineData("https://someone@github.com/", false)]
    [InlineData("C:\\Windows\\System32\\calc.exe", false)]
    [InlineData("", false)]
    public void OnlyGitHubPagesAreOpened(string address, bool opened) => ShellOpen.IsGitHub(address).Should().Be(opened);
}
