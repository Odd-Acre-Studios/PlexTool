using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlexTool.App.Services;
using PlexTool.Core;
using PlexTool.Core.Naming;
using PlexTool.Core.Planning;
using PlexTool.Core.Settings;

namespace PlexTool.App.ViewModels;

/// <summary>One file of the preview, with a checkbox if it can be renamed.</summary>
public sealed partial class RenameRowViewModel(RenameOp op, bool isPicked) : ObservableObject
{
    public string SourcePath => op.SourcePath;
    public string? TargetPath => op.TargetPath;
    public bool CanRename => op.Status == RenameStatus.WillRename;

    [ObservableProperty] public partial bool IsPicked { get; set; } = isPicked && op.Status == RenameStatus.WillRename;

    public string Title => op.TargetName ?? op.SourceName;

    public string Detail => op.Status switch
    {
        RenameStatus.WillRename => "from " + op.SourceName,
        RenameStatus.AlreadyCorrect => "Already has the right name",
        RenameStatus.Collision => $"{op.SourceName} stays as it is, because that name is already taken",
        _ => "Stays as it is, because its name has no season and episode, such as S01E02",
    };

    public string StateText => op.Status switch
    {
        RenameStatus.WillRename => "Will rename",
        RenameStatus.AlreadyCorrect => "Correct",
        RenameStatus.Collision => "Name taken",
        _ => "No episode",
    };

    public bool IsGood => op.Status == RenameStatus.AlreadyCorrect;
    public bool IsWarning => op.Status is RenameStatus.Collision or RenameStatus.NoEpisodePattern;
}

/// <summary>
/// Gives the files of a library the names Plex understands. They are renamed where they are and never copied, so Plex keeps what was watched.
/// Nothing is written until Rename, and then only the picked rows.
/// </summary>
public sealed partial class RenameViewModel(AppHost host, MessagesViewModel messages)
    : FolderPageViewModel(host, messages, "Rename", Pencil, "Give the files of a library the names Plex understands. They stay where they are, so Plex keeps what you watched.")
{
    private const string Pencil = "M12 20h9 M16.5 3.5a2.12 2.12 0 0 1 3 3L7 19l-4 1 1-4z";

    private bool _pickingMany;

    public ObservableCollection<RenameRowViewModel> Rows { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMovies), nameof(IsShows))]
    public partial MediaKind Kind { get; private set; } = MediaKind.Movie;

    public bool IsMovies => Kind == MediaKind.Movie;
    public bool IsShows => Kind == MediaKind.Show;
    public bool HasRows => Rows.Count > 0;
    public int PickedCount => Rows.Count(row => row.IsPicked);
    public string PickedText => $"{PickedCount} of {Rows.Count(row => row.CanRename)} picked";
    public string RenameText => PickedCount == 0 ? "Rename" : "Rename " + Count(PickedCount, "file");

    protected override string PreviewHint => "Preview lists every file with its new name. Nothing changes until you rename.";

    private bool CanPreview => IsIdle && !NeedsSetup;
    private bool CanRename => IsIdle && PickedCount > 0;
    private bool CanPick => IsIdle && Rows.Any(row => row.CanRename);

    partial void OnKindChanged(MediaKind value) => ForgetPreview();

    [RelayCommand]
    private void Choose(MediaKind kind) => Kind = kind;

    [RelayCommand(CanExecute = nameof(CanPick))]
    private void PickAll() => PickEach(true);

    [RelayCommand(CanExecute = nameof(CanPick))]
    private void PickNone() => PickEach(false);

    private void PickEach(bool pick)
    {
        _pickingMany = true;
        foreach (RenameRowViewModel row in Rows.Where(row => row.CanRename))
            row.IsPicked = pick;
        _pickingMany = false;
        PickChanged();
    }

    [RelayCommand(CanExecute = nameof(CanPreview))]
    private Task Preview() => WhileBusy("Reading the library...", async () =>
    {
        Func<IMediaFileSystem, IReadOnlyList<RenameOp>> plan = Planner();
        Show(await OnFiles(plan), []);
    });

    [RelayCommand(CanExecute = nameof(CanRename))]
    private Task Rename() => WhileBusy("Renaming...", async () =>
    {
        List<(string From, string To)> picked = [.. Rows.Where(row => row.IsPicked).Select(row => (row.SourcePath, row.TargetPath!))];
        HashSet<string> left = [.. Rows.Where(row => row.CanRename && !row.IsPicked).Select(row => row.SourcePath)];
        Func<IMediaFileSystem, IReadOnlyList<RenameOp>> plan = Planner();
        (int renamed, IReadOnlyList<RenameOp>? now) = await OnFiles(files => Carry(files, picked, plan));

        string text = renamed == 0 ? "Nothing was renamed." : $"Renamed {Count(renamed, "file")}.";
        if (renamed < picked.Count)
            text += $" {Count(picked.Count - renamed, "file")} couldn't be renamed and kept the old name.";
        if (now is null)
            text += " The library couldn't be read again afterwards. Preview shows how it is now.";
        Show(now ?? [], left);
        if (now is null)
            Summary = "";
        if (renamed == picked.Count && now is not null)
            Messages.Success(text);
        else
            Messages.Warning(text);
    });

    /// <summary>One file that can't be renamed doesn't stop the others. Gives how many were, and what the library looks like then.</summary>
    private static (int Renamed, IReadOnlyList<RenameOp>? Now) Carry(IMediaFileSystem files, List<(string From, string To)> picked,
        Func<IMediaFileSystem, IReadOnlyList<RenameOp>> plan)
    {
        int renamed = 0;
        foreach ((string from, string to) in picked)
        {
            try
            {
                files.Move(from, to);
                renamed++;
            }
            catch (Exception)
            {
                // Such as a name that was taken after the preview. The count tells it.
            }
        }
        try
        {
            return (renamed, plan(files));
        }
        catch (Exception)
        {
            return (renamed, null);
        }
    }

    private Func<IMediaFileSystem, IReadOnlyList<RenameOp>> Planner()
    {
        AppSettings settings = Host.Settings.Current;
        HashSet<string> extensions = new(settings.MediaExtensions, StringComparer.OrdinalIgnoreCase);
        if (IsMovies)
        {
            string movies = IsLocal ? LocalFolder() : Needed(settings.RemoteMoviesPath, "movies folder");
            return files => RenamePlanner.PlanMovies(files, movies, extensions);
        }
        string shows = IsLocal ? LocalFolder() : Needed(settings.RemoteShowsPath, "shows folder");
        PlexNamer namer = new(settings.NamingScheme);
        return files => RenamePlanner.PlanShows(files, shows, extensions, namer);
    }

    /// <param name="left">Files that were left out before and stay so.</param>
    private void Show(IReadOnlyList<RenameOp> plan, HashSet<string> left)
    {
        foreach (RenameRowViewModel row in Rows)
            row.PropertyChanged -= OnRowChanged;
        Rows.Clear();
        foreach (RenameOp op in plan)
        {
            RenameRowViewModel row = new(op, !left.Contains(op.SourcePath));
            row.PropertyChanged += OnRowChanged;
            Rows.Add(row);
        }
        Summary = Words(plan);
        OnPropertyChanged(nameof(HasRows));
        PickChanged();
    }

    protected override void ForgetPreview()
    {
        if (IsBusy)
            return;
        Show([], []);
        Summary = "";
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_pickingMany)
            PickChanged();
    }

    private void PickChanged()
    {
        OnPropertyChanged(nameof(PickedText));
        OnPropertyChanged(nameof(RenameText));
        RenameCommand.NotifyCanExecuteChanged();
    }

    protected override void CanRunChanged()
    {
        PreviewCommand.NotifyCanExecuteChanged();
        RenameCommand.NotifyCanExecuteChanged();
        PickAllCommand.NotifyCanExecuteChanged();
        PickNoneCommand.NotifyCanExecuteChanged();
    }

    private static string Words(IReadOnlyList<RenameOp> plan)
    {
        if (plan.Count == 0)
            return "No video or subtitle files were found.";
        List<string> parts = [Number(RenameStatus.WillRename) + " to rename", Number(RenameStatus.AlreadyCorrect) + " already correct"];
        if (Number(RenameStatus.Collision) is > 0 and int taken)
            parts.Add($"{taken} whose name is taken");
        if (Number(RenameStatus.NoEpisodePattern) is > 0 and int unknown)
            parts.Add($"{unknown} without an episode");
        return string.Join(", ", parts) + ".";

        int Number(RenameStatus status) => plan.Count(op => op.Status == status);
    }
}
