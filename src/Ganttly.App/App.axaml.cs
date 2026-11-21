using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Ganttly.App.Views;
using Ganttly.IO;
using Ganttly.State;

namespace Ganttly.App;

public sealed partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Reopen the last project opened or saved; the sample on a first start.
            var settings = AppSettings.ForThisMachine();
            var start = Startup.Load(settings);
            var controller = new ProjectController(start.Project);
            if (start.Path is not null) controller.Opened(start.Project, start.Path);
            desktop.MainWindow = new MainWindow(controller, settings, start.Notice);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
