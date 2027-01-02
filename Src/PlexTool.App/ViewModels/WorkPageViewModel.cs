using CommunityToolkit.Mvvm.ComponentModel;
using PlexTool.App.Services;
using PlexTool.Core;
using PlexTool.Core.Settings;

namespace PlexTool.App.ViewModels;

/// <summary>A page that does work which takes a while: one thing at a time, off the UI thread, with what went wrong in the message bar.</summary>
public abstract partial class WorkPageViewModel(AppHost host, MessagesViewModel messages, string title, string icon, string tip) : PageViewModel(title, icon, tip)
{
    protected AppHost Host { get; } = host;
    protected MessagesViewModel Messages { get; } = messages;

    /// <summary>What the rows come down to, or what is going on.</summary>
    [ObservableProperty] public partial string Summary { get; protected set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    partial void OnIsBusyChanged(bool value) => CanRunChanged();

    /// <summary>The commands have to ask again whether they can run.</summary>
    protected abstract void CanRunChanged();

    protected async Task WhileBusy(string doing, Func<Task> work)
    {
        IsBusy = true;
        string before = Summary;
        Summary = doing;
        try
        {
            await work();
        }
        catch (Exception error)
        {
            Summary = before;
            Messages.Error(error.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Connects, works off the UI thread, and disconnects.</summary>
    protected Task<T> OnServer<T>(Func<IMediaFileSystem, T> work)
    {
        AppSettings settings = Host.Settings.Current;
        Secrets secrets = Host.Secrets.Current;
        return Task.Run(async () =>
        {
            IMediaFileSystem files = await Host.Server.ConnectAsync(settings, secrets);
            using IDisposable? connection = files as IDisposable;
            return work(files);
        });
    }

    protected static string Needed(string path, string what) =>
        string.IsNullOrWhiteSpace(path) ? throw new InvalidOperationException($"The {what} isn't in Settings yet.") : path;

    protected static string Count(int number, string what) => number == 1 ? $"1 {what}" : $"{number} {what}s";
}
