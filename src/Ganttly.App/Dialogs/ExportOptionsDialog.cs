using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ganttly.App.Gantt;

namespace Ganttly.App.Dialogs;

/// <summary>
/// The PNG export options: Standard (100%) or As on screen. Closes with the day
/// width to export at, or null if cancelled.
/// </summary>
public sealed class ExportOptionsDialog : DialogWindow
{
    public ExportOptionsDialog(double screenDayWidth) : base("Export chart as PNG", new StackPanel())
    {
        const double STANDARD = GanttLayout.DEFAULT_DAY_WIDTH;
        static string Pct(double w) => $"{Math.Round(w / STANDARD * 100)}%";

        Standard = Option("Standard (100%)", "The same every time, whatever the screen shows.");
        Standard.IsChecked = true;
        OnScreen = Option($"As on screen ({Pct(screenDayWidth)})", "The zoom you are using now.");

        var body = (StackPanel)((StackPanel)Content!).Children[1];
        body.Spacing = 6;
        body.Children.Add(new TextBlock { Text = "Zoom", FontWeight = FontWeight.SemiBold });
        body.Children.Add(Standard);
        body.Children.Add(OnScreen);

        Cancel = AddButton("Cancel", () => Close(null));
        Export = AddButton("Export…", () => Close(OnScreen.IsChecked == true ? screenDayWidth : STANDARD), isDefault: true);
    }

    public RadioButton Standard { get; }
    public RadioButton OnScreen { get; }
    public Button Cancel { get; }
    public Button Export { get; }

    private static RadioButton Option(string title, string subtitle) => new()
    {
        GroupName = "zoom",
        Content = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = title },
                new TextBlock { Text = subtitle, FontSize = 12, Foreground = GanttColors.Brush(GanttColors.Muted) },
            },
        },
        VerticalContentAlignment = VerticalAlignment.Center,
    };

    /// <summary>Asks which zoom to export at; null if cancelled.</summary>
    public static Task<double?> Ask(Window owner, double screenDayWidth) =>
        new ExportOptionsDialog(screenDayWidth).ShowDialog<double?>(owner);
}
