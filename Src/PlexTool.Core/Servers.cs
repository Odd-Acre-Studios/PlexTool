using PlexTool.Core.Settings;

namespace PlexTool.Core;

/// <summary>The box with the media on it.</summary>
public interface IMediaServer
{
    /// <summary>Connects and gives its files. Dispose what comes back: that ends the connection.</summary>
    Task<IMediaFileSystem> ConnectAsync(AppSettings settings, Secrets secrets, CancellationToken ct = default);

    /// <summary>Connects with settings that may not be saved yet, and says how it went.</summary>
    Task<SshTestResult> TestAsync(AppSettings settings, Secrets secrets, CancellationToken ct = default);
}

/// <summary>Outcome of an SSH connection test.</summary>
/// <param name="Ok">True if the connection (and auth, and host-key check) succeeded.</param>
/// <param name="Message">A user-facing, secret-free status line.</param>
/// <param name="LearnedFingerprint">
/// The server's SHA-256 host-key fingerprint observed during the attempt. On a first-ever connect
/// this should be saved to settings so later connects can detect a change.
/// </param>
/// <param name="FingerprintMismatch">True if the server's host key differs from the trusted one.</param>
public sealed record SshTestResult(bool Ok, string Message, string? LearnedFingerprint, bool FingerprintMismatch);

/// <summary>The Plex server.</summary>
public interface IPlex
{
    /// <summary>Lists the server's library sections. Also serves as the "Test Plex" action.</summary>
    Task<PlexResult> GetSectionsAsync(string baseUrl, string? token, CancellationToken ct = default);

    /// <summary>Asks for a scan of one path as Plex sees it, or of the whole section without one.</summary>
    Task<PlexResult> RefreshAsync(string baseUrl, string? token, string? sectionId, string? scanPath, CancellationToken ct = default);
}

/// <summary>A Plex library section (a "library" in the Plex UI).</summary>
/// <param name="Key">The section id used in API paths, e.g. "1".</param>
/// <param name="Type">"movie", "show", "artist", etc.</param>
/// <param name="Title">The display name, e.g. "Movies".</param>
public sealed record PlexSection(string Key, string Type, string Title)
{
    /// <summary>What the section dropdowns show, e.g. "Movies (movie)".</summary>
    public string Display => $"{Title} ({Type})";
}

/// <summary>Outcome of a call to Plex.</summary>
public sealed record PlexResult(bool Ok, string Message, IReadOnlyList<PlexSection> Sections);
