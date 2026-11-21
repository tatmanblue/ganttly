namespace Ganttly.Engine;

/// <summary>Working-day arithmetic: Monday to Friday, minus the project's holidays.</summary>
public sealed class WorkCalendar
{
    private readonly HashSet<DateOnly> holidays;

    public WorkCalendar(IEnumerable<DateOnly> holidays)
    {
        this.holidays = [.. holidays];
    }

    public bool IsWorkday(DateOnly d) =>
        d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidays.Contains(d);

    /// <summary><paramref name="d"/> if it is a working day, else the next one.</summary>
    public DateOnly OnOrAfter(DateOnly d)
    {
        while (!IsWorkday(d)) d = d.AddDays(1);
        return d;
    }

    /// <summary>
    /// Like Excel's WORKDAY: <paramref name="n"/> working days after
    /// <paramref name="d"/> (before it when n is negative), not counting d itself.
    /// </summary>
    public DateOnly AddWorkdays(DateOnly d, int n)
    {
        var step = n >= 0 ? 1 : -1;
        var left = Math.Abs(n);
        while (left > 0)
        {
            d = d.AddDays(step);
            if (IsWorkday(d)) left--;
        }
        return d;
    }

    /// <summary>Like Excel's NETWORKDAYS: working days from a to b, both included.</summary>
    public int WorkdaysBetween(DateOnly a, DateOnly b)
    {
        var n = 0;
        for (var x = a; x <= b; x = x.AddDays(1))
        {
            if (IsWorkday(x)) n++;
        }
        return n;
    }
}
