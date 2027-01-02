using Avalonia.Controls;

namespace PlexTool.App.Views;

/// <summary>What a page offers while it can't work yet because something isn't in Settings.</summary>
public sealed partial class OpenSettingsButton : Button
{
    public OpenSettingsButton() => InitializeComponent();

    protected override Type StyleKeyOverride => typeof(Button);
}
