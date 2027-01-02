using System.Globalization;

namespace PlexTool.App.Services;

/// <summary>A saved file that was there but couldn't be used. Never says what was in it.</summary>
/// <param name="KeptAs">What the file is called now; null when it couldn't be renamed, and then it is never written over.</param>
public sealed record UnreadableFile(string? KeptAs)
{
    /// <summary>Renames the file, so that saving again can't replace it.</summary>
    public static UnreadableFile SetAside(string path)
    {
        string name = $"{Path.GetFileName(path)}.unreadable-{DateTimeOffset.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture)}";
        try
        {
            File.Move(path, Path.Combine(Path.GetDirectoryName(path) ?? "", name), overwrite: true);
            return new UnreadableFile(name);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new UnreadableFile((string?)null);
        }
    }

    public string Tell(string what, string instead) => $"Your {what} couldn't be read, so the app started with {instead}. " + (KeptAs is null
        ? "The old file is in use by something else, so changes are not saved this time."
        : $"The old file is kept as {KeptAs}.");
}
