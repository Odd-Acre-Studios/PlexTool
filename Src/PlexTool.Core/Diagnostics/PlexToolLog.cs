namespace PlexTool.Core.Diagnostics;

/// <summary>The lines only this app writes.</summary>
public sealed partial class DiagLog
{
    /// <summary>Without the reason: that comes from reading the secrets.</summary>
    public void SecretsUnreadable(string? keptAs) => Emit(DiagLevel.Warn, "Secrets",
        $"the file can't be used; {(keptAs is null ? "it couldn't be renamed, so nothing is saved this time" : "kept as " + keptAs)}");

    public void SecretsNotSaved() => Emit(DiagLevel.Warn, "Secrets", "not saved");
}
