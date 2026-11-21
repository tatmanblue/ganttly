using System.Globalization;
using System.Text.RegularExpressions;
using Ganttly.Model;

namespace Ganttly.State;

/// <summary>The predecessor text the grid's After column shows and reads: "2, 5+3, 7-1".</summary>
public static partial class DependencyText
{
    /// <summary>
    /// Reads a predecessor list such as "2, 5+3, 7-1": task ids, each with an
    /// optional lag in working days. Returns null if any part isn't valid.
    /// </summary>
    public static List<Dependency>? Parse(string text)
    {
        var result = new List<Dependency>();
        foreach (var part in Separators().Split(text).Where(s => s.Length > 0))
        {
            var m = Item().Match(part);
            if (!m.Success || !int.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, out var id)) return null;
            var lag = 0;
            if (m.Groups[3].Success)
            {
                if (!int.TryParse(m.Groups[3].Value, CultureInfo.InvariantCulture, out lag)) return null;
                if (m.Groups[2].Value == "-") lag = -lag;
            }
            result.Add(new Dependency(id, lag));
        }
        return result;
    }

    public static string Format(IEnumerable<Dependency> deps) => string.Join(", ", deps);

    [GeneratedRegex(@"[,;\s]+")]
    private static partial Regex Separators();

    [GeneratedRegex(@"^(\d+)(?:([+-])(\d+))?$")]
    private static partial Regex Item();
}

/// <summary>Days as the grid shows them ("Mon 11/2") and the forms it accepts.</summary>
public static partial class DayText
{
    private static readonly string[] Weekdays = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

    /// <summary>"Mon 11/2".</summary>
    public static string Format(DateOnly d) => $"{Weekdays[(int)d.DayOfWeek]} {d.Month}/{d.Day}";

    /// <summary>
    /// Reads "11/2", "11/2/2026", "Mon 11/2" or "2026-11-02". A date without a
    /// year takes the year that puts it nearest to <paramref name="near"/>.
    /// </summary>
    public static DateOnly? Parse(string text, DateOnly near)
    {
        var s = LeadingWord().Replace(text.Trim(), "", 1);
        var m = Iso().Match(s);
        if (m.Success) return Valid(Num(m, 1), Num(m, 2), Num(m, 3));
        m = MonthDay().Match(s);
        if (!m.Success) return null;
        int month = Num(m, 1), day = Num(m, 2);
        if (m.Groups[3].Success)
        {
            var y = Num(m, 3);
            return Valid(y < 100 ? 2000 + y : y, month, day);
        }
        DateOnly? best = null;
        foreach (var y in new[] { near.Year - 1, near.Year, near.Year + 1 })
        {
            if (Valid(y, month, day) is { } c &&
                (best is null || Math.Abs(c.DayNumber - near.DayNumber) < Math.Abs(best.Value.DayNumber - near.DayNumber)))
            {
                best = c;
            }
        }
        return best;
    }

    private static int Num(Match m, int group) => int.Parse(m.Groups[group].Value, CultureInfo.InvariantCulture);

    private static DateOnly? Valid(int y, int m, int d) =>
        y is >= 1 and <= 9999 && m is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(y, m) ? new DateOnly(y, m, d) : null;

    [GeneratedRegex(@"^[A-Za-z]+\s+")]
    private static partial Regex LeadingWord();

    [GeneratedRegex(@"^(\d{4})-(\d{1,2})-(\d{1,2})$")]
    private static partial Regex Iso();

    [GeneratedRegex(@"^(\d{1,2})/(\d{1,2})(?:/(\d{2}|\d{4}))?$")]
    private static partial Regex MonthDay();
}
