using Avalonia.Data.Converters;
using PlexTool.Core.Naming;
using PlexTool.Core.Settings;

namespace PlexTool.App.ViewModels;

/// <summary>Values as the views spell them.</summary>
public static class Words
{
    public static readonly IValueConverter SignIn = new FuncValueConverter<SshAuthMethod, string>(method => method == SshAuthMethod.Password ? "Password" : "Key file");

    public static readonly IValueConverter Naming = new FuncValueConverter<NamingScheme, string>(scheme => scheme == NamingScheme.ScriptLegacy ? "Show Name s01e01" : "Show Name - S01E01");
}
