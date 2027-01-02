using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using PlexTool.App.Services;

namespace PlexTool.App;

public sealed partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            RunningApp running = new(Program.CreateHost(), Program.Instance);
            desktop.MainWindow = running.Window;
            desktop.Exit += (_, _) => running.Dispose();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
