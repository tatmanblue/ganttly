using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ganttly.App.Gantt;
using Ganttly.IO;
using Ganttly.State;
using Material.Icons;
using Material.Icons.Avalonia;

namespace Ganttly.App.Dialogs;

/// <summary>Project name, start, deadline and holidays.</summary>
public sealed partial class ProjectSettingsDialog : DialogWindow
{
    private readonly ProjectController _controller;
    private readonly TextBox _name;
    private readonly CalendarDatePicker _start;
    private readonly CalendarDatePicker _deadline;
    private readonly TextBox _holidays;
    private readonly TextBlock _holidayError;

    public ProjectSettingsDialog(ProjectController controller) : base("Project settings", new StackPanel())
    {
        _controller = controller;
        var p = controller.Project;
        _name = new TextBox { Text = p.Name, Width = 420 };
        _start = DatePicker(p.Start);
        _deadline = DatePicker(p.Deadline);
        var clearDeadline = new Button
        {
            Content = new MaterialIcon { Kind = MaterialIconKind.Close, Width = 16, Height = 16 },
            Classes = { "tool" },
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(clearDeadline, "No deadline");
        clearDeadline.Click += (_, _) => _deadline.SelectedDate = null;
        _holidays = new TextBox
        {
            Text = string.Join("\n", p.Holidays.Order().Select(ProjectFile.FormatDate)),
            AcceptsReturn = true,
            MinHeight = 80,
            MaxHeight = 180,
            Width = 420,
            TextWrapping = TextWrapping.NoWrap,
        };
        _holidayError = new TextBlock { Foreground = GanttColors.Brush(GanttColors.Problem), IsVisible = false, FontSize = 12 };

        var body = (StackPanel)((StackPanel)Content!).Children[1];
        body.Spacing = 10;
        body.Children.Add(Labelled("Name", _name));
        body.Children.Add(Labelled("Start", _start));
        body.Children.Add(Labelled("Deadline", new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { _deadline, clearDeadline } }));
        body.Children.Add(new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = "Holidays (one date per line, e.g. 2026-11-26)" },
                _holidays,
                new TextBlock { Text = "Weekends are always non-working.", FontSize = 12, Foreground = GanttColors.Brush(GanttColors.Muted) },
                _holidayError,
            },
        });

        AddButton("Cancel", Close);
        AddButton("Save", Save, isDefault: true);
    }

    private static CalendarDatePicker DatePicker(DateOnly? d) => new()
    {
        SelectedDate = d?.ToDateTime(TimeOnly.MinValue),
        DisplayDate = (d ?? DateOnly.FromDateTime(DateTime.Now)).ToDateTime(TimeOnly.MinValue),
        SelectedDateFormat = CalendarDatePickerFormat.Custom,
        CustomDateFormatString = "ddd M/d/yyyy",
        PlaceholderText = "None",
        Width = 180,
    };

    private static DockPanel Labelled(string label, Control control)
    {
        var text = new TextBlock { Text = label, Width = 90, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(text, Dock.Left);
        return new DockPanel { Children = { text, control } };
    }

    /// <summary>The holidays typed, one per line (anything after two spaces, a tab or # is a comment), or null if a line isn't a date.</summary>
    internal static List<DateOnly>? ParseHolidays(string text, DateOnly near)
    {
        var result = new List<DateOnly>();
        foreach (var line in text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0))
        {
            if (DayText.Parse(Comment().Split(line)[0], near) is not { } d) return null;
            result.Add(d);
        }
        return result;
    }

    private void Save()
    {
        var start = _start.SelectedDate is { } s ? DateOnly.FromDateTime(s) : _controller.Project.Start;
        var holidays = ParseHolidays(_holidays.Text ?? "", start);
        if (holidays is null)
        {
            _holidayError.Text = "Each line must be a date such as 2026-11-26 or 11/26.";
            _holidayError.IsVisible = true;
            return;
        }
        var name = (_name.Text ?? "").Trim();
        DateOnly? deadline = _deadline.SelectedDate is { } dl ? DateOnly.FromDateTime(dl) : null;
        _controller.UpdateProject(
            name: name.Length == 0 ? _controller.Project.Name : name,
            start: start,
            deadline: deadline,
            clearDeadline: deadline is null,
            holidays: holidays);
        Close();
    }

    [GeneratedRegex(@"\s{2,}|\t|#")]
    private static partial Regex Comment();
}
