using System.Text.Json;
using System.Text.Json.Serialization;

namespace PlexTool.App.Services;

/// <summary>
/// Loads and saves <see cref="AppSettings"/> as a single hand-editable JSON file. This file
/// holds NO secrets - credentials go through <see cref="SecretStore"/> instead.
/// </summary>
public sealed class SettingsStore(string filePath)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Why the saved settings weren't used, if they weren't. The user is told.</summary>
    public UnreadableFile? Problem { get; private set; }

    /// <summary>Reads the settings file, or returns defaults if it is missing. One that can't be used is set aside, never lost.</summary>
    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(filePath))
                return new AppSettings();
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(filePath), Options) ?? throw new JsonException("The file holds no settings.");
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            Problem = UnreadableFile.SetAside(filePath);
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        if (Problem is { KeptAs: null })
            return;
        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllText(filePath, JsonSerializer.Serialize(settings, Options));
    }
}
