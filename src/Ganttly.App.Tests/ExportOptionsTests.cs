using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Ganttly.App.Dialogs;

namespace Ganttly.App.Tests;

public class ExportOptionsTests
{
    private static double? Choose(double screen, bool onScreen = false, bool cancel = false)
    {
        var owner = new Window { Width = 800, Height = 600 };
        owner.Show();
        var dialog = new ExportOptionsDialog(screen);
        var result = dialog.ShowDialog<double?>(owner);
        Dispatcher.UIThread.RunJobs();
        if (onScreen) dialog.OnScreen.IsChecked = true;
        (cancel ? dialog.Cancel : dialog.Export).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.True(result.IsCompleted);
        owner.Close();
        return result.Result;
    }

    [AvaloniaFact]
    public void The_export_uses_the_standard_100_percent_zoom_unless_As_on_screen_is_chosen() =>
        Assert.Equal(22, Choose(screen: 44)); // standard by default, not the 200% on screen

    [AvaloniaFact]
    public void As_on_screen_exports_at_the_current_zoom_and_the_option_shows_it()
    {
        Assert.Contains("As on screen (200%)", ((TextBlock)((StackPanel)new ExportOptionsDialog(44).OnScreen.Content!).Children[0]).Text);
        Assert.Equal(44, Choose(screen: 44, onScreen: true));
    }

    [AvaloniaFact]
    public void Cancel_exports_nothing() => Assert.Null(Choose(screen: 44, cancel: true));

    [AvaloniaFact]
    public void Holidays_one_date_per_line_with_comments()
    {
        var near = new DateOnly(2026, 11, 2);
        Assert.Equal([new DateOnly(2026, 11, 26), new DateOnly(2026, 12, 25)],
            ProjectSettingsDialog.ParseHolidays("2026-11-26  Thanksgiving\n\n12/25 # Christmas\n", near));
        Assert.Null(ProjectSettingsDialog.ParseHolidays("someday", near));
    }
}
