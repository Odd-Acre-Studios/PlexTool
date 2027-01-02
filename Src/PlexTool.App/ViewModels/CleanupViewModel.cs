using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlexTool.App.Services;
using PlexTool.Core;
using PlexTool.Core.Cleanup;
using PlexTool.Core.Paths;
using PlexTool.Core.Settings;

namespace PlexTool.App.ViewModels;

/// <summary>Which folder of the server to look in.</summary>
public enum CleanupFolder
{
    Movies,
    Shows,
    Staging,
    Custom,
}

public enum CleanupRowState
{
    WillDelete,
    Deleted,
    Kept,
    Failed,
}

/// <summary>One folder of the preview, or of the cleanup that was just done.</summary>
public sealed record CleanupRow(CleanupRowState State, string Path)
{
    private int NameStart => Path.LastIndexOfAny(['/', '\\']) + 1;

    public string Title => Path[NameStart..];

    public string Detail => State switch
    {
        CleanupRowState.Kept => "Stays, because it changed since the preview: " + Path,
        CleanupRowState.Failed => "Couldn't be deleted: " + Path,
        _ => "in " + Path[..Math.Max(1, NameStart - 1)],
    };

    public string StateText => State switch
    {
        CleanupRowState.WillDelete => "Will delete",
        CleanupRowState.Deleted => "Deleted",
        CleanupRowState.Kept => "Kept",
        _ => "Failed",
    };

    public bool IsGood => State == CleanupRowState.Deleted;
    public bool IsWarning => State is CleanupRowState.Kept or CleanupRowState.Failed;
}

/// <summary>
/// Deletes empty folders, never files. Only what the preview listed is deleted, and only if it is still empty by then.
/// </summary>
public sealed partial class CleanupViewModel : FolderPageViewModel
{
    private const string Bin = "M3 6h18 M8 6V4a1 1 0 0 1 1-1h6a1 1 0 0 1 1 1v2 M6 6l1 14a1 1 0 0 0 1 1h8a1 1 0 0 0 1-1l1-14 M10 11v6 M14 11v6";

    private AppSettings _startedWith;

    public CleanupViewModel(AppHost host, MessagesViewModel messages)
        : base(host, messages, "Cleanup", Bin, "Delete folders with nothing in them. Files are never touched.")
    {
        _startedWith = host.Settings.Current;
        TakeDefaults(_startedWith);
        host.Settings.Changed += settings =>
        {
            if ((settings.CleanupMinAgeMinutes, settings.CleanupPruneParents) != (_startedWith.CleanupMinAgeMinutes, _startedWith.CleanupPruneParents)
                || !settings.CleanupExclusions.SequenceEqual(_startedWith.CleanupExclusions))
                TakeDefaults(settings);
            _startedWith = settings;
        };
    }

    public ObservableCollection<CleanupRow> Rows { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMovies), nameof(IsShows), nameof(IsStaging), nameof(IsCustom))]
    public partial CleanupFolder Folder { get; private set; } = CleanupFolder.Staging;

    [ObservableProperty] public partial string CustomPath { get; set; } = "";
    [ObservableProperty] public partial int MinAgeMinutes { get; set; }
    [ObservableProperty] public partial bool PruneParents { get; set; }
    [ObservableProperty] public partial string ExclusionsText { get; set; } = "";

    public bool IsMovies => Folder == CleanupFolder.Movies;
    public bool IsShows => Folder == CleanupFolder.Shows;
    public bool IsStaging => Folder == CleanupFolder.Staging;
    public bool IsCustom => Folder == CleanupFolder.Custom;
    public bool HasRows => Rows.Count > 0;
    private int ToDelete => Rows.Count(row => row.State == CleanupRowState.WillDelete);
    public string DeleteText => ToDelete == 0 ? "Delete" : "Delete " + Count(ToDelete, "folder");

    protected override string PreviewHint => "Preview lists the empty folders. Nothing is deleted until you press Delete.";

    private bool CanPreview => IsIdle && !NeedsSetup;
    private bool CanDelete => IsIdle && ToDelete > 0;

    partial void OnFolderChanged(CleanupFolder value) => ForgetPreview();
    partial void OnCustomPathChanged(string value) => ForgetPreview();
    partial void OnMinAgeMinutesChanged(int value) => ForgetPreview();
    partial void OnPruneParentsChanged(bool value) => ForgetPreview();
    partial void OnExclusionsTextChanged(string value) => ForgetPreview();

    [RelayCommand]
    private void Choose(CleanupFolder folder) => Folder = folder;

    [RelayCommand(CanExecute = nameof(CanPreview))]
    private Task Preview() => WhileBusy("Looking for empty folders...", async () =>
    {
        Func<IMediaFileSystem, IReadOnlyList<string>> find = Finder();
        IReadOnlyList<string> found = await OnFiles(find);
        Show([.. found.Select(path => new CleanupRow(CleanupRowState.WillDelete, path))],
            found.Count == 0 ? "No empty folders were found." : $"{Count(found.Count, "empty folder")} found.");
    });

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private Task Delete() => WhileBusy("Deleting empty folders...", async () =>
    {
        List<string> listed = [.. Rows.Where(row => row.State == CleanupRowState.WillDelete).Select(row => row.Path)];
        Func<IMediaFileSystem, IReadOnlyList<string>> find = Finder();
        List<CleanupRow> rows = await OnFiles(files => Carry(files, listed, find));

        int deleted = rows.Count(row => row.State == CleanupRowState.Deleted);
        Show(rows, "");
        string text = deleted == 0 ? "Nothing was deleted." : $"Deleted {Count(deleted, "empty folder")}.";
        if (deleted == rows.Count)
            Messages.Success(text);
        else
            Messages.Warning($"{text} {Count(rows.Count - deleted, "folder")} stayed.");
    });

    /// <summary>Looks again first: a download may have started in a listed folder since. The list goes from the deepest folder up.</summary>
    private static List<CleanupRow> Carry(IMediaFileSystem files, List<string> listed, Func<IMediaFileSystem, IReadOnlyList<string>> find)
    {
        HashSet<string> stillEmpty = [.. find(files)];
        List<CleanupRow> rows = [];
        foreach (string path in listed)
        {
            CleanupRowState state = CleanupRowState.Kept;
            if (stillEmpty.Contains(path))
            {
                try
                {
                    files.Delete(path);
                    state = CleanupRowState.Deleted;
                }
                catch (Exception)
                {
                    state = CleanupRowState.Failed;
                }
            }
            rows.Add(new CleanupRow(state, path));
        }
        return rows;
    }

    private Func<IMediaFileSystem, IReadOnlyList<string>> Finder()
    {
        string root = Root();
        DateTimeOffset now = Host.Time.GetUtcNow();
        TimeSpan age = TimeSpan.FromMinutes(Math.Max(0, MinAgeMinutes));
        bool parents = PruneParents;
        string[] exclusions = ExclusionsText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return files => EmptyFolderScanner.FindRemovable(files, root, now, age, exclusions, parents);
    }

    private string Root()
    {
        AppSettings settings = Host.Settings.Current;
        return IsLocal ? LocalFolder() : Folder switch
        {
            CleanupFolder.Movies => Needed(settings.RemoteMoviesPath, "movies folder"),
            CleanupFolder.Shows => Needed(settings.RemoteShowsPath, "shows folder"),
            CleanupFolder.Staging => Needed(settings.StagingPath, "staging folder"),
            _ => CustomFolder(),
        };
    }

    private string CustomFolder()
    {
        string path = CustomPath.Trim();
        string[] parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return path.StartsWith('/') && parts.Length > 0 && parts.All(PosixPath.IsSafeSegment)
            ? PosixPath.Normalize(path)
            : throw new InvalidOperationException("Enter the whole path of a folder on the server, such as /srv/media/downloads.");
    }

    private void TakeDefaults(AppSettings settings)
    {
        MinAgeMinutes = settings.CleanupMinAgeMinutes;
        PruneParents = settings.CleanupPruneParents;
        ExclusionsText = string.Join(Environment.NewLine, settings.CleanupExclusions);
    }

    private void Show(IReadOnlyList<CleanupRow> rows, string summary)
    {
        Rows.Clear();
        foreach (CleanupRow row in rows)
            Rows.Add(row);
        Summary = summary;
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(DeleteText));
        DeleteCommand.NotifyCanExecuteChanged();
    }

    protected override void ForgetPreview()
    {
        if (!IsBusy)
            Show([], "");
    }

    protected override void CanRunChanged()
    {
        PreviewCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }
}
