using PlexTool.Core;
using PlexTool.Core.Settings;

namespace PlexTool.App.Screens;

/// <summary>A media server in memory. The demo, the pictures and the tests use it, so none of them ever reaches a real one.</summary>
internal sealed class PretendServer : IMediaServer
{
    /// <summary>What is on it. Connections come and go, and this stays.</summary>
    public PretendFiles Files { get; } = new PretendFiles()
        .Add("/srv/media/downloads/Night.Train.2019.1080p/night.train.2019.1080p.mkv", "/srv/media/downloads/Night.Train.2019.1080p/night.train.2019.en.srt",
            "/srv/media/downloads/Night.Train.2019.1080p/readme.txt",
            "/srv/media/downloads/Harbor.Lights.S01/Harbor.Lights.S01E01.mkv", "/srv/media/downloads/Harbor.Lights.S01/Harbor.Lights.S01E02.mkv",
            "/srv/media/downloads/Harbor.Lights.S01/Harbor.Lights.S01E03.mkv", "/srv/media/downloads/Harbor.Lights.S01/Harbor.Lights.Extras.mkv",
            "/srv/media/downloads/paper.moons.2021.mp4",
            "/srv/media/shows/Harbor Lights/Season 01/Harbor Lights - S01E01.mkv", "/srv/media/movies/Quiet River (2016)/Quiet River (2016).mkv");

    /// <summary>When set, connecting waits for this.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <summary>When set, connecting fails with this.</summary>
    public Exception? Failure { get; set; }

    /// <summary>What the last connection was made with.</summary>
    public (AppSettings Settings, Secrets Secrets)? LastUsed { get; private set; }

    /// <summary>What a test of the connection finds.</summary>
    public SshTestResult TestResult { get; set; } = new(true, "Connected to the server. 1 folder in the movies library.", "SHA256:pretendpretendpretendpretendpretendpretend", false);

    public async Task<IMediaFileSystem> ConnectAsync(AppSettings settings, Secrets secrets, CancellationToken ct = default)
    {
        LastUsed = (settings, secrets);
        if (Gate is not null)
            await Gate.Task;
        return Failure is null ? Files : throw Failure;
    }

    public async Task<SshTestResult> TestAsync(AppSettings settings, Secrets secrets, CancellationToken ct = default)
    {
        LastUsed = (settings, secrets);
        if (Gate is not null)
            await Gate.Task;
        return TestResult;
    }
}

/// <summary>Files and folders in memory, with the server's rules: a move never replaces anything, and only empty folders can be deleted.</summary>
internal sealed class PretendFiles : IMediaFileSystem
{
    private readonly Lock _gate = new();
    private readonly SortedSet<string> _files = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _folders = new(StringComparer.Ordinal);

    public string Description => "media@files.example.com";
    public char DirectorySeparator => '/';

    /// <summary>When everything on it last changed.</summary>
    public DateTimeOffset Changed { get; set; } = StoppedClock.Moment.AddDays(-1);

    /// <summary>A file that can't be moved, or a folder that can't be deleted.</summary>
    public string? Stuck { get; set; }

    public IReadOnlyList<string> All
    {
        get
        {
            lock (_gate)
                return [.. _files];
        }
    }

    public PretendFiles Add(params string[] files)
    {
        foreach (string file in files)
        {
            CreateDirectory(file[..file.LastIndexOf('/')]);
            lock (_gate)
                _files.Add(file);
        }
        return this;
    }

    public string Combine(string basePath, string child) => basePath.TrimEnd('/') + "/" + child.TrimStart('/');

    public bool DirectoryExists(string path)
    {
        lock (_gate)
            return _folders.Contains(path.TrimEnd('/'));
    }

    public bool FileExists(string path)
    {
        lock (_gate)
            return _files.Contains(path);
    }

    public IReadOnlyList<MediaEntry> List(string path)
    {
        lock (_gate)
        {
            string folder = path.TrimEnd('/');
            if (!_folders.Contains(folder))
                throw new IOException("No such file");
            return [.. Inside(_folders, folder, MediaEntryKind.Directory), .. Inside(_files, folder, MediaEntryKind.File)];
        }
    }

    private IEnumerable<MediaEntry> Inside(SortedSet<string> paths, string folder, MediaEntryKind kind) => paths
        .Where(path => path.LastIndexOf('/') == folder.Length && path.StartsWith(folder + "/", StringComparison.Ordinal))
        .Select(path => new MediaEntry(path[(folder.Length + 1)..], path, kind, 0, Changed));

    public void CreateDirectory(string path)
    {
        lock (_gate)
        {
            string current = "";
            foreach (string part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
                _folders.Add(current += "/" + part);
        }
    }

    public void Move(string source, string destination)
    {
        lock (_gate)
        {
            if (_files.Contains(destination) || _folders.Contains(destination))
                throw new IOException($"Destination already exists: {destination}");
            if (source == Stuck || !_files.Remove(source))
                throw new IOException("Failure");
            _files.Add(destination);
        }
    }

    public void Delete(string path)
    {
        if (path == Stuck || (DirectoryExists(path) && List(path).Count > 0))
            throw new IOException("Failure");
        lock (_gate)
        {
            _files.Remove(path);
            _folders.Remove(path);
        }
    }

    public Stream OpenRead(string path) => new MemoryStream();

    public Stream OpenWrite(string path) => new MemoryStream();
}

/// <summary>A Plex server that writes down which scans it was asked for.</summary>
internal sealed class PretendPlex : IPlex
{
    public List<(string? Section, string? Path)> Scans { get; } = [];

    /// <summary>When set, everything is refused with this text.</summary>
    public string? Refusal { get; set; }

    public Task<PlexResult> GetSectionsAsync(string baseUrl, string? token, CancellationToken ct = default) =>
        Task.FromResult(Refusal is not null ? new PlexResult(false, Refusal, []) : new PlexResult(true, "Connected to Plex. It has 2 libraries.", [new PlexSection("3", "movie", "Movies"), new PlexSection("7", "show", "TV Shows")]));

    public Task<PlexResult> RefreshAsync(string baseUrl, string? token, string? sectionId, string? scanPath, CancellationToken ct = default)
    {
        if (Refusal is not null)
            return Task.FromResult(new PlexResult(false, Refusal, []));
        Scans.Add((sectionId, scanPath));
        return Task.FromResult(new PlexResult(true, scanPath is null ? "Plex library scan triggered." : $"Plex scan triggered for {scanPath}.", []));
    }
}
