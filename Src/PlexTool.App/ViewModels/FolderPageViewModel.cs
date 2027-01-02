using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlexTool.App.Services;
using PlexTool.Core;
using PlexTool.Platform;

namespace PlexTool.App.ViewModels;

/// <summary>A page that works on a folder of the server or of this PC: it shows a preview first, and then does what the preview says.</summary>
public abstract partial class FolderPageViewModel : WorkPageViewModel
{
    protected FolderPageViewModel(AppHost host, MessagesViewModel messages, string title, string icon, string tip) : base(host, messages, title, icon, tip) =>
        host.Settings.Changed += _ => ServerChanged();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsServer), nameof(IsLocal))]
    public partial OperationTarget Target { get; private set; } = OperationTarget.Server;

    /// <summary>The folder on this PC.</summary>
    [ObservableProperty] public partial string LocalRoot { get; set; } = "";

    public bool IsServer => Target == OperationTarget.Server;
    public bool IsLocal => Target == OperationTarget.Local;

    /// <summary>The server can't be reached before its address is in the settings.</summary>
    public bool NeedsSetup => IsServer && string.IsNullOrWhiteSpace(Host.Settings.Current.SshHost);

    /// <summary>What the empty list says.</summary>
    public string Hint => NeedsSetup ? "Say where your server is first. You can also work on a folder of this PC." : PreviewHint;

    protected abstract string PreviewHint { get; }

    [RelayCommand]
    private void ChooseTarget(OperationTarget target) => Target = target;

    partial void OnTargetChanged(OperationTarget value)
    {
        ServerChanged();
        ForgetPreview();
    }

    partial void OnLocalRootChanged(string value) => ForgetPreview();

    /// <summary>A preview made with other choices would show something else than what then happens.</summary>
    protected abstract void ForgetPreview();

    protected Task<T> OnFiles<T>(Func<IMediaFileSystem, T> work) => IsLocal ? Task.Run(() => work(new LocalMediaFileSystem())) : OnServer(work);

    protected string LocalFolder()
    {
        string folder = LocalRoot.Trim();
        if (folder.Length == 0)
            throw new InvalidOperationException("Choose a folder on this PC first.");
        if (!Path.IsPathFullyQualified(folder))
            throw new InvalidOperationException(@"Enter the whole path of the folder, such as D:\Media\Movies.");
        return Directory.Exists(folder) ? folder : throw new InvalidOperationException("That folder doesn't exist on this PC.");
    }

    private void ServerChanged()
    {
        OnPropertyChanged(nameof(NeedsSetup));
        OnPropertyChanged(nameof(Hint));
        CanRunChanged();
    }
}
