using System.Text.Json.Serialization;

namespace PlexTool.Core.Settings;

/// <summary>
/// What the user signs in with. Kept apart from <see cref="AppSettings"/> and only ever written encrypted, so there is exactly one
/// place on disk for secrets. Never in a log, a message or an error.
/// </summary>
/// <remarks>The names in the file are those of version 0.1.3 and older.</remarks>
public sealed record Secrets : ISettings<Secrets>
{
    public static int CurrentVersion => 1;

    public int Version { get; init; } = CurrentVersion;

    /// <summary>SSH password, when password auth is used. Prefer key auth and leave this null.</summary>
    [JsonPropertyName("SshPassword")] public string? SshPassword { get; init; }

    /// <summary>Passphrase protecting the SSH private key, if the key has one.</summary>
    [JsonPropertyName("SshKeyPassphrase")] public string? SshKeyPassphrase { get; init; }

    /// <summary>The Plex "X-Plex-Token" used to trigger library scans.</summary>
    [JsonPropertyName("PlexToken")] public string? PlexToken { get; init; }

    public Secrets Checked() => this with { Version = CurrentVersion };

    /// <summary>A record would print its values, and then a stray log line could hold them.</summary>
    public override string ToString() => nameof(Secrets);
}
