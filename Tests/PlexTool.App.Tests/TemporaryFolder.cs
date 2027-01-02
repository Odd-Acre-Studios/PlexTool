namespace PlexTool.App.Tests;

/// <summary>A folder of the test's own, gone afterwards.</summary>
internal sealed class TemporaryFolder : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("PlexTool.Tests.").FullName;

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
