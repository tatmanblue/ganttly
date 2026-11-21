using Ganttly.Engine;

namespace Ganttly.App.Gantt;

/// <summary>Sizes and the date range shared by the grid, the chart and the PNG export.</summary>
public sealed class GanttLayout
{
    /// <summary>Pixels per day at 100% zoom: the screen's default, and the standard PNG export.</summary>
    public const double DEFAULT_DAY_WIDTH = 22;

    public const double ROW_HEIGHT = 28;
    public const double HEADER_HEIGHT = 44;

    public GanttLayout(Schedule schedule, double dayWidth = DEFAULT_DAY_WIDTH, DateOnly? today = null)
    {
        Schedule = schedule;
        DayWidth = dayWidth;
        Today = today ?? DateOnly.FromDateTime(DateTime.Now);
        var first = schedule.Start;
        var last = schedule.Finish;
        if (schedule.Project.Deadline is { } deadline && deadline > last) last = deadline;
        // A little room on both sides, starting on a Monday.
        first = first.AddDays(-(Weekday(first) - 1 + 7));
        last = last.AddDays(14 - (Weekday(last) - 1));
        RangeStart = first;
        Days = last.DayNumber - first.DayNumber + 1;
    }

    public Schedule Schedule { get; }
    public double DayWidth { get; }
    public DateOnly Today { get; }
    public DateOnly RangeStart { get; }
    public int Days { get; }

    public double Width => Days * DayWidth;
    public double RowsHeight => Schedule.Project.Tasks.Count * ROW_HEIGHT;

    public double XOf(DateOnly d) => (d.DayNumber - RangeStart.DayNumber) * DayWidth;
    public DateOnly DayAt(int i) => RangeStart.AddDays(i);

    /// <summary>ISO weekday: Monday 1 to Sunday 7.</summary>
    public static int Weekday(DateOnly d) => ((int)d.DayOfWeek + 6) % 7 + 1;
}
