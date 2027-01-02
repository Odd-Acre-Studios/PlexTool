using CommunityToolkit.Mvvm.ComponentModel;

namespace PlexTool.App.ViewModels;

/// <summary>A page and its entry in the side rail.</summary>
public abstract partial class PageViewModel(string title, string icon, string tip) : ObservableObject
{
    public string Title { get; } = title;

    /// <summary>The rail icon's path, on a 24 by 24 canvas.</summary>
    public string Icon { get; } = icon;

    /// <summary>What the page is for, shown when its rail entry is pointed at.</summary>
    public string Tip { get; } = tip;

    /// <summary>Whether this is the page on screen.</summary>
    [ObservableProperty] public partial bool IsOpen { get; set; }
}
