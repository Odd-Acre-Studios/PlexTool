using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlexTool.App.Services;
using PlexTool.Core;
using PlexTool.Core.Naming;
using PlexTool.Core.Planning;
using PlexTool.Core.Settings;

namespace PlexTool.App.ViewModels;

/// <summary>A file or folder waiting in the staging folder.</summary>
public sealed record StagingItem(string Name, string FullPath, bool IsDirectory);

public enum ImportRowState
{
    WillMove,
    Moved,
    Failed,
    AlreadyThere,
    NoEpisode,
}

/// <summary>One file of the preview, or of the import that was just done.</summary>
public sealed record ImportRow(ImportRowState State, string Source, string? Target)
{
    public string Title => Target ?? Source;

    public string Detail => State switch
    {
        ImportRowState.AlreadyThere => $"{Source} stays where it is, because that name is already taken",
        ImportRowState.NoEpisode => "Stays where it is, because its name has no season and episode, such as S01E02",
        ImportRowState.Failed => $"{Source} couldn't be moved",
        _ => "from " + Source,
    };

    public string StateText => State switch
    {
        ImportRowState.WillMove => "Will move",
        ImportRowState.Moved => "Moved",
        ImportRowState.Failed => "Failed",
        ImportRowState.AlreadyThere => "Name taken",
        _ => "No episode",
    };

    public bool IsGood => State == ImportRowState.Moved;
    public bool IsWarning => State is ImportRowState.Failed or ImportRowState.AlreadyThere or ImportRowState.NoEpisode;
}

/// <summary>
/// Moves something from the server's staging folder into the library under its Plex name, then asks Plex to scan it. Staging and the library are on
/// the same disk, so a move is a rename on the server and takes no time. Nothing is written until Import.
/// </summary>
public sealed partial class ImportPageViewModel : PageViewModel
{
    private const string ArrowIntoTray = "M12 3v12 M7 10l5 5 5-5 M3 15v4a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-4";

    private readonly AppHost _host;
    private readonly MessagesViewModel _messages;

    public ImportPageViewModel(AppHost host, MessagesViewModel messages)
        : base("Import", ArrowIntoTray, "Move new downloads from the staging folder into the library, with names Plex understands.")
    {
        _host = host;
        _messages = messages;
        Year = host.Time.GetLocalNow().Year;
        host.Settings.Changed += _ => OnPropertyChanged(nameof(NeedsSetup));
    }

    public ObservableCollection<StagingItem> Items { get; } = [];
    public ObservableCollection<ImportRow> Rows { get; } = [];

    /// <summary>Nothing can be listed before the server and its staging folder are in the settings.</summary>
    public bool NeedsSetup => string.IsNullOrWhiteSpace(_host.Settings.Current.SshHost) || string.IsNullOrWhiteSpace(_host.Settings.Current.StagingPath);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EmptyText), nameof(IsListEmpty), nameof(CountText))]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(PreviewHint))]
    [NotifyCanExecuteChangedFor(nameof(PreviewCommand), nameof(ImportCommand))]
    public partial StagingItem? Selected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMovie), nameof(IsShow))]
    public partial MediaKind Kind { get; private set; } = MediaKind.Movie;

    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial int Year { get; set; }
    [ObservableProperty] public partial bool RemoveSourceWhenEmpty { get; set; } = true;
    [ObservableProperty] public partial bool TriggerPlexScan { get; set; } = true;

    /// <summary>What the rows below come down to, or what is going on.</summary>
    [ObservableProperty] public partial string Summary { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(LoadCommand), nameof(PreviewCommand), nameof(ImportCommand))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;
    public bool IsMovie => Kind == MediaKind.Movie;
    public bool IsShow => Kind == MediaKind.Show;
    public bool HasSelection => Selected is not null;
    public bool HasRows => Rows.Count > 0;
    public bool IsListEmpty => Items.Count == 0;
    public string CountText => Items.Count == 0 ? "" : $"{Items.Count}";
    public string EmptyText => IsLoaded ? "The staging folder is empty." : "Load shows what is waiting in the staging folder.";
    public string PreviewHint => HasSelection
        ? "Preview shows where each file goes. Nothing changes until you import."
        : "Pick something on the left to import it.";

    private bool CanLoad => !IsBusy;
    private bool CanRun => !IsBusy && HasSelection;

    partial void OnSelectedChanged(StagingItem? value)
    {
        // The name of the file or folder is a start for the title.
        if (value is not null)
            Name = value.IsDirectory ? value.Name : WithoutExtension(value.Name);
        ForgetPreview();
    }

    partial void OnKindChanged(MediaKind value) => ForgetPreview();

    partial void OnNameChanged(string value) => ForgetPreview();

    partial void OnYearChanged(int value) => ForgetPreview();

    /// <summary>A preview made with other choices would show names that the import doesn't use.</summary>
    private void ForgetPreview()
    {
        if (!IsBusy)
            Show([], "");
    }

    [RelayCommand]
    private void Choose(MediaKind kind) => Kind = kind;

    [RelayCommand(CanExecute = nameof(CanLoad))]
    private Task Load() => WhileBusy("Looking in the staging folder...", async () =>
    {
        string staging = Needed(_host.Settings.Current.StagingPath, "staging folder");
        List<StagingItem> found = await OnServer(files => files.List(staging)
            .OrderByDescending(entry => entry.IsDirectory)
            .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .Select(entry => new StagingItem(entry.Name, entry.FullPath, entry.IsDirectory))
            .ToList());

        string? picked = Selected?.FullPath;
        Items.Clear();
        foreach (StagingItem item in found)
            Items.Add(item);
        IsLoaded = true;
        ItemsChanged();
        Selected = Items.FirstOrDefault(item => item.FullPath == picked);
        Show([], "");
    });

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task Preview() => WhileBusy("Reading the files...", async () =>
    {
        Func<IMediaFileSystem, ImportPlan> plan = Planner();
        ImportPlan planned = await OnServer(plan);
        Show([.. planned.Files.Select(file => new ImportRow(Planned(file.Status), file.SourceName, file.TargetName))], Words(planned));
    });

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task Import() => WhileBusy("Importing...", async () =>
    {
        StagingItem item = Selected!;
        MediaKind kind = Kind;
        bool removeSource = RemoveSourceWhenEmpty && item.IsDirectory;
        Func<IMediaFileSystem, ImportPlan> plan = Planner();
        Done done = await OnServer(files => Carry(files, plan(files), item, removeSource));

        int moved = done.Rows.Count(row => row.State == ImportRowState.Moved);
        bool smooth = moved > 0 && done.Rows.All(row => row.State == ImportRowState.Moved);
        string text = moved == 0 ? "Nothing was imported." : $"Imported {Count(moved, "file")} into {done.Folder}.";
        if (moved > 0 && moved < done.Rows.Count)
            text += $" {Count(done.Rows.Count - moved, "file")} stayed in staging.";
        if (done.SourceRemoved)
            text += " The empty staging folder is gone.";
        if (moved > 0 && TriggerPlexScan)
        {
            AppSettings settings = _host.Settings.Current;
            PlexResult scan = await _host.Plex.RefreshAsync(settings.PlexBaseUrl, _host.Secrets.Current.PlexToken,
                kind == MediaKind.Movie ? settings.PlexMoviesSectionId : settings.PlexShowsSectionId, settings.ToPlexPath(done.Folder));
            text += " " + scan.Message;
            smooth &= scan.Ok;
        }

        Show(done.Rows, done.Rows.Count == 0 ? "No video or subtitle files were found in it." : "");
        if (done.SourceIsGone)
        {
            Items.Remove(item);
            ItemsChanged();
        }
        if (smooth)
            _messages.Success(text);
        else
            _messages.Warning(text);
    });

    private sealed record Done(IReadOnlyList<ImportRow> Rows, string Folder, bool SourceRemoved, bool SourceIsGone);

    /// <summary>Does what was planned. One file that can't be moved doesn't stop the others.</summary>
    private static Done Carry(IMediaFileSystem files, ImportPlan plan, StagingItem item, bool removeSource)
    {
        if (plan.Files.Any(file => file.Status == ImportStatus.WillMove))
        {
            foreach (string folder in plan.DirectoriesToCreate)
                files.CreateDirectory(folder);
        }

        List<ImportRow> rows = [];
        foreach (ImportFileOp file in plan.Files)
        {
            ImportRowState state = Planned(file.Status);
            if (state == ImportRowState.WillMove)
            {
                try
                {
                    files.Move(file.SourcePath, file.TargetPath!);
                    state = ImportRowState.Moved;
                }
                catch (Exception)
                {
                    state = ImportRowState.Failed;
                }
            }
            rows.Add(new ImportRow(state, file.SourceName, file.TargetName));
        }

        bool removed = false;
        if (removeSource && files.DirectoryExists(item.FullPath) && files.List(item.FullPath).Count == 0)
        {
            files.Delete(item.FullPath);
            removed = true;
        }
        bool gone = removed || (!item.IsDirectory && rows.Any(row => row.State == ImportRowState.Moved));
        return new Done(rows, plan.ScanPath, removed, gone);
    }

    /// <summary>Checks the choices, and gives the plan they lead to.</summary>
    private Func<IMediaFileSystem, ImportPlan> Planner()
    {
        AppSettings settings = _host.Settings.Current;
        string source = Selected!.FullPath;
        string name = Name.Trim();
        int year = Year;
        if (name.Length == 0)
            throw new InvalidOperationException("Enter a title first.");
        PlexNamer namer = new(settings.NamingScheme);
        HashSet<string> extensions = new(settings.MediaExtensions, StringComparer.OrdinalIgnoreCase);
        if (Kind == MediaKind.Show)
        {
            string shows = Needed(settings.RemoteShowsPath, "shows folder");
            return files => ImportPlanner.PlanShow(files, source, shows, namer, name, extensions);
        }
        if (year is < 1888 or > 2100)
            throw new InvalidOperationException("The year has to be between 1888 and 2100.");
        string movies = Needed(settings.RemoteMoviesPath, "movies folder");
        return files => ImportPlanner.PlanMovie(files, source, movies, namer, name, year, extensions);
    }

    private static string Needed(string path, string what) =>
        string.IsNullOrWhiteSpace(path) ? throw new InvalidOperationException($"The {what} isn't in Settings yet.") : path;

    /// <summary>Connects, works off the UI thread, and disconnects.</summary>
    private Task<T> OnServer<T>(Func<IMediaFileSystem, T> work)
    {
        AppSettings settings = _host.Settings.Current;
        Secrets secrets = _host.Secrets.Current;
        return Task.Run(async () =>
        {
            IMediaFileSystem files = await _host.Server.ConnectAsync(settings, secrets);
            using IDisposable? connection = files as IDisposable;
            return work(files);
        });
    }

    private async Task WhileBusy(string doing, Func<Task> work)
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
            _messages.Error(error.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Show(IReadOnlyList<ImportRow> rows, string summary)
    {
        Rows.Clear();
        foreach (ImportRow row in rows)
            Rows.Add(row);
        Summary = summary;
        OnPropertyChanged(nameof(HasRows));
    }

    private void ItemsChanged()
    {
        OnPropertyChanged(nameof(IsListEmpty));
        OnPropertyChanged(nameof(CountText));
    }

    private static ImportRowState Planned(ImportStatus status) => status switch
    {
        ImportStatus.WillMove => ImportRowState.WillMove,
        ImportStatus.Collision => ImportRowState.AlreadyThere,
        _ => ImportRowState.NoEpisode,
    };

    private static string Words(ImportPlan plan)
    {
        if (plan.Files.Count == 0)
            return "No video or subtitle files were found in it.";
        int move = plan.Files.Count(file => file.Status == ImportStatus.WillMove);
        string stay = plan.Files.Count > move ? $" {Count(plan.Files.Count - move, "file")} will stay." : "";
        return $"{Count(move, "file")} will move to {plan.ScanPath}.{stay}";
    }

    private static string Count(int number, string what) => number == 1 ? $"1 {what}" : $"{number} {what}s";

    private static string WithoutExtension(string fileName)
    {
        int dot = fileName.LastIndexOf('.');
        return dot > 0 ? fileName[..dot] : fileName;
    }
}
