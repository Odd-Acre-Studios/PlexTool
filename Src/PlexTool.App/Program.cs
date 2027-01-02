using System.Security;
using Avalonia;
using PlexTool.App.Screens;
using PlexTool.App.Services;
using PlexTool.Core;
using PlexTool.Platform;
using Velopack;

namespace PlexTool.App;

internal static class Program
{
    /// <summary>Makes what the app runs on, once Avalonia is ready for it.</summary>
    public static Func<AppHost> CreateHost { get; private set; } = () => AppHost.CreateDemo();

    public static ISingleInstance? Instance { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        // First of all: the installer starts the app to let this do its work, and it may end the program here.
        // Without auto-apply: with an update waiting, a second launch would install it at once, and Velopack then ends the copy
        // that is open before it can save. Updates install on quit instead.
        VelopackApp.Build().SetAutoApplyOnStartup(false).OnBeforeUninstallFastCallback(_ => LeaveWindowsClean()).Run();

        int pictures = Array.IndexOf(args, "--screenshot");
        if (pictures >= 0)
            return Screenshots.Run(args.ElementAtOrDefault(pictures + 1));

        // The demo keeps nothing, so it may run beside anything.
        if (args.Contains("--demo"))
            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

        ThisCopy copy = ThisCopy.Find();
        using SingleInstance instance = new(copy.InstanceName);
        if (!instance.TryBecomeFirst())
        {
            instance.ShowFirst();
            return 0;
        }
        Instance = instance;
        CreateHost = () => CreateRealHost(copy);
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    private static AppHost CreateRealHost(ThisCopy copy)
    {
        AutoStart? autoStart = copy.Kind == Copy.Installed && AppHost.OffersStartWithWindows ? new AutoStart(Environment.ProcessPath!) : null;
        string earlier = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppHost.Name);
        AppHost host = AppHost.CreateReal(copy.Kind, copy.Paths, new VelopackUpdater(AppHost.RepositoryUrl), earlier, autoStart);
        Try(() => autoStart?.KeepCurrent(), host.Log.StartWithWindowsFailed);
        return host;
    }

    /// <summary>Uninstalling takes the app out of Windows' startup, where it would point at nothing.</summary>
    private static void LeaveWindowsClean() => Try(() => new AutoStart(Environment.ProcessPath!).Forget(), _ => { });

    /// <summary>A company's rules can block the registry. The app runs without it.</summary>
    private static void Try(Action change, Action<Exception> failed)
    {
        try
        {
            change();
        }
        catch (Exception error) when (error is UnauthorizedAccessException or SecurityException or IOException)
        {
            failed(error);
        }
    }

    /// <summary>Also used by the visual designer.</summary>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}
