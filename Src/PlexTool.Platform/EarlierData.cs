using PlexTool.Core;
using PlexTool.Core.Settings;

namespace PlexTool.Platform;

/// <summary>Files an earlier version of the app kept in another folder.</summary>
public static class EarlierData
{
    /// <summary>
    /// The first time, copies them to where they are kept now. The old ones stay, for another copy of the app that still uses them. A dev copy
    /// takes nothing: it has data of its own on purpose. Throws an IOException or UnauthorizedAccessException when it can't.
    /// </summary>
    /// <param name="files">Old path and new path. The last one marks that it was done, so that should be the settings.</param>
    public static void BringAlong(Copy copy, params (string Earlier, string Now)[] files)
    {
        if (copy is not (Copy.Installed or Copy.Portable) || File.Exists(files[^1].Now))
            return;
        foreach ((string earlier, string now) in files)
        {
            if (!File.Exists(earlier) || File.Exists(now))
                continue;
            Directory.CreateDirectory(Path.GetDirectoryName(now)!);
            // Beside itself first, so that a half copied file is never taken for the real one.
            string temporary = $"{now}.{Environment.ProcessId}.tmp";
            File.Copy(earlier, temporary, overwrite: true);
            File.Move(temporary, now);
        }
    }
}

/// <summary>
/// Used instead of the real file when <see cref="EarlierData.BringAlong"/> failed. The app then starts with the defaults, tells the user, and writes
/// nothing: a new file would keep the earlier one from ever being brought along.
/// </summary>
public sealed class HeldBackFile(Exception why) : ISettingsFile
{
    public string? Read() => throw new IOException(why.Message, why);

    public void Write(string text) => throw new IOException(why.Message, why);

    public string? SetAside() => null;
}
