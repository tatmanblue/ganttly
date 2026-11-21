using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Ganttly.App.Grid;
using Ganttly.App.Tests;
using Ganttly.App.Views;
using Ganttly.IO;
using Ganttly.State;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace Ganttly.App.Tests;

/// <summary>The app on the headless platform, drawing with Skia so pictures can be checked.</summary>
public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
        .WithInterFont();

    /// <summary>The main window on the sample project, 1600 × 1000, laid out and drawn.</summary>
    public static MainWindow Open(ProjectController? controller = null, AppSettings? settings = null, double width = 1600, double height = 1000)
    {
        var window = new MainWindow(controller ?? new ProjectController(SampleProject.Load()), settings) { Width = width, Height = height };
        window.Show();
        window.Pump();
        return window;
    }

    /// <summary>Runs queued work and a layout pass.</summary>
    public static void Pump(this Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    public static TaskGridRow RowFor(this Window w, int id) =>
        w.GetVisualDescendants().OfType<TaskGridRow>().Single(r => r.TaskId == id);

    public static T Find<T>(this Control root, string name) where T : Control =>
        root.GetLogicalDescendants().OfType<T>().FirstOrDefault(c => c.Name == name)
        ?? root.GetVisualDescendants().OfType<T>().FirstOrDefault(c => c.Name == name)
        ?? throw new InvalidOperationException($"No {typeof(T).Name} named {name}.");

    public static IEnumerable<TextBlock> Texts(this Control root) =>
        root.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible);

    public static bool ShowsText(this Control root, string text) => root.Texts().Any(t => t.Text == text);

    public static bool ShowsTextContaining(this Control root, string text) => root.Texts().Any(t => t.Text?.Contains(text, StringComparison.Ordinal) == true);

    /// <summary>The centre of <paramref name="c"/> in window coordinates.</summary>
    public static Point Centre(this Control c, Window window) =>
        c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), window)!.Value;

    /// <summary>The left edge of <paramref name="c"/> in window coordinates.</summary>
    public static double Left(this Control c, Window window) => c.TranslatePoint(default, window)!.Value.X;

    public static double Right(this Control c, Window window) => c.Left(window) + c.Bounds.Width;

    /// <summary>A mouse drag from the centre of <paramref name="c"/>, <paramref name="dx"/> pixels sideways.</summary>
    public static void Drag(this Window window, Control c, double dx)
    {
        var from = c.Centre(window);
        window.MouseMove(from);
        window.MouseDown(from, MouseButton.Left);
        window.MouseMove(from + new Point(dx / 2, 0), RawInputModifiers.LeftMouseButton);
        window.MouseMove(from + new Point(dx, 0), RawInputModifiers.LeftMouseButton);
        window.MouseUp(from + new Point(dx, 0), MouseButton.Left);
        window.Pump();
    }

    public static void DoubleClick(this Window window, Control c)
    {
        var at = c.Centre(window);
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        window.Pump();
    }

    public static void Click(this Window window, Control c)
    {
        var at = c.Centre(window);
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        window.Pump();
    }
}
