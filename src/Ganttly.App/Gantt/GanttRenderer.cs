using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Ganttly.Model;

namespace Ganttly.App.Gantt;

/// <summary>
/// Draws the chart: the two-line date header and the rows. The screen
/// (<see cref="GanttHeaderView"/>, <see cref="GanttBodyView"/>) and the PNG export
/// use the same code, so the export always matches what you see.
/// </summary>
public static class GanttRenderer
{
    public static readonly FontFamily Font = new("fonts:Inter#Inter, $Default");
    private static readonly Typeface Regular = new(Font);
    private static readonly Typeface Bold = new(Font, FontStyle.Normal, FontWeight.SemiBold);

    private static readonly string[] Months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

    private static IImmutableSolidColorBrush BrushOf(Color c) => GanttColors.Brush(c);
    private static ImmutablePen PenOf(Color c, double thickness = 1) => new(GanttColors.Brush(c), thickness);

    /// <summary>
    /// The date header: month names over weekday letters and day numbers. Only
    /// the days that overlap [<paramref name="fromX"/>, <paramref name="toX"/>) are drawn.
    /// </summary>
    public static void DrawHeader(DrawingContext ctx, GanttLayout l, double fromX = 0, double toX = double.PositiveInfinity)
    {
        var cal = l.Schedule.Calendar;
        var deadline = l.Schedule.Project.Deadline;
        const double HEIGHT = GanttLayout.HEADER_HEIGHT;
        ctx.FillRectangle(Brushes.White, new Rect(0, 0, l.Width, HEIGHT));
        var (first, last) = VisibleDays(l, fromX, toX);
        // The month label of the first visible day, so a month that started off-screen is still named.
        var labelled = false;
        for (var i = first; i <= last; i++)
        {
            var d = l.DayAt(i);
            var x = i * l.DayWidth;
            if (!cal.IsWorkday(d)) ctx.FillRectangle(BrushOf(GanttColors.Weekend), new Rect(x, 18, l.DayWidth, HEIGHT - 18));
            var isDeadline = deadline == d;
            if (isDeadline) ctx.FillRectangle(BrushOf(GanttColors.Deadline.WithAlpha(0.18)), new Rect(x, 18, l.DayWidth, HEIGHT - 18));
            if (i == 0 || d.Day == 1 || !labelled)
            {
                var labelX = d.Day == 1 || i == 0 ? x : Math.Max(x, fromX);
                if (d.Day == 1 || i == 0 || labelX + 60 < l.XOf(new DateOnly(d.Year, d.Month, 1).AddMonths(1)))
                {
                    DrawText(ctx, $"{Months[d.Month - 1]} {d.Year}", new Point(labelX + 3, 2), 11, bold: true);
                }
                if (i != 0 && d.Day == 1) ctx.DrawLine(PenOf(GanttColors.WeekLine), new Point(x, 0), new Point(x, 18));
                labelled = true;
            }
            var style = isDeadline ? GanttColors.Deadline : d == l.Today ? GanttColors.Text : GanttColors.Muted;
            var wide = l.DayWidth >= 14;
            if (wide) DrawText(ctx, "MTWTFSS"[GanttLayout.Weekday(d) - 1].ToString(), new Point(x + l.DayWidth / 2, 18), 9, style, center: true);
            // Zoomed far out, only Mondays are numbered so the numbers don't overlap.
            if (wide || d.DayOfWeek == DayOfWeek.Monday)
            {
                DrawText(ctx, d.Day.ToString(CultureInfo.InvariantCulture), new Point(x + (wide ? l.DayWidth / 2 : 1), 29), 9,
                    style, center: wide, bold: d == l.Today);
            }
        }
        ctx.DrawLine(PenOf(GanttColors.WeekLine), new Point(0, HEIGHT - 0.5), new Point(l.Width, HEIGHT - 0.5));
    }

    /// <summary>
    /// The rows: weekend shading, bars, milestones, links, today and the
    /// deadline, <paramref name="height"/> tall (at least the rows).
    /// </summary>
    public static void DrawBody(DrawingContext ctx, GanttLayout l, double height, int? selected = null)
    {
        var s = l.Schedule;
        var p = s.Project;
        height = Math.Max(height, l.RowsHeight);
        const double ROW = GanttLayout.ROW_HEIGHT;
        ctx.FillRectangle(Brushes.White, new Rect(0, 0, l.Width, height));

        // Non-working days and the deadline column.
        for (var i = 0; i < l.Days; i++)
        {
            var d = l.DayAt(i);
            var x = i * l.DayWidth;
            if (!s.Calendar.IsWorkday(d)) ctx.FillRectangle(BrushOf(GanttColors.Weekend), new Rect(x, 0, l.DayWidth, height));
            if (d.DayOfWeek == DayOfWeek.Monday) ctx.DrawLine(PenOf(GanttColors.GridLine), new Point(x, 0), new Point(x, height));
            if (p.Deadline == d) ctx.FillRectangle(BrushOf(GanttColors.Deadline.WithAlpha(0.12)), new Rect(x, 0, l.DayWidth, height));
        }

        // Row lines and the selected row.
        for (var r = 0; r < p.Tasks.Count; r++)
        {
            var y = r * ROW;
            if (r == selected) ctx.FillRectangle(BrushOf(GanttColors.Selected), new Rect(0, y, l.Width, ROW));
            ctx.DrawLine(PenOf(GanttColors.GridLine), new Point(0, y + ROW - 0.5), new Point(l.Width, y + ROW - 0.5));
        }

        DrawLinks(ctx, l);

        // Bars.
        var block = -1;
        for (var r = 0; r < p.Tasks.Count; r++)
        {
            var t = p.Tasks[r];
            if (t.OutlineLevel == 0) block++;
            var colour = GanttColors.Palette[Math.Max(block, 0) % GanttColors.Palette.Count];
            var d = s[t.Id];
            var y = r * ROW;
            var cy = y + ROW / 2;
            // Status (leaves only): Done gets a tick after the bar; Cancelled is a
            // dashed outline with no fill.
            var status = d.IsSummary ? WorkStatus.NotStarted : t.Status;
            bool done = status == WorkStatus.Done, cancelled = status == WorkStatus.Cancelled;
            if (d.IsMilestone)
            {
                var c = new Point(l.XOf(d.Start) + l.DayWidth / 2, cy);
                if (cancelled) ctx.DrawGeometry(null, Dashed(GanttColors.Muted), Diamond(c, 6));
                else ctx.DrawGeometry(BrushOf(d.Problem is null ? colour : GanttColors.Problem), null, Diamond(c, 6));
                var textX = c.X + 10;
                if (done)
                {
                    DrawTick(ctx, new Point(textX, cy));
                    textX += 13;
                }
                DrawText(ctx, t.Name, new Point(textX, y + 7), 10, GanttColors.Muted);
                continue;
            }
            var left = l.XOf(d.Start);
            var right = l.XOf(d.Finish) + l.DayWidth;
            if (d.IsSummary)
            {
                ctx.FillRectangle(BrushOf(GanttColors.Summary), new Rect(left, y + 9, right - left, 6));
                var caps = new StreamGeometry();
                using (var g = caps.Open())
                {
                    g.BeginFigure(new Point(left, y + 9), true);
                    g.LineTo(new Point(left + 6, y + 9));
                    g.LineTo(new Point(left, y + 21));
                    g.EndFigure(true);
                    g.BeginFigure(new Point(right, y + 9), true);
                    g.LineTo(new Point(right - 6, y + 9));
                    g.LineTo(new Point(right, y + 21));
                    g.EndFigure(true);
                }
                ctx.DrawGeometry(BrushOf(GanttColors.Summary), null, caps);
            }
            else
            {
                var bar = new Rect(left, y + 6, right - left, ROW - 12);
                if (cancelled)
                {
                    ctx.DrawRectangle(null, Dashed(GanttColors.Muted), bar, 3, 3);
                }
                else
                {
                    ctx.DrawRectangle(BrushOf(colour.WithAlpha(0.28)), null, bar, 3, 3);
                    // Working-day segments only, so a bar breaks over weekends and holidays.
                    for (var day = d.Start; day <= d.Finish; day = day.AddDays(1))
                    {
                        if (s.Calendar.IsWorkday(day)) ctx.FillRectangle(BrushOf(colour), new Rect(l.XOf(day), y + 6, l.DayWidth, ROW - 12));
                    }
                }
                if (done) DrawTick(ctx, new Point(right + 4, cy));
                if (t.PercentComplete > 0 && !done && !cancelled)
                {
                    var w = (right - left) * t.PercentComplete / 100;
                    ctx.FillRectangle(BrushOf(Colors.Black.WithAlpha(0.35)), new Rect(left, y + 12, w, 4));
                }
            }
            if (d.Problem is not null)
            {
                ctx.DrawRectangle(null, PenOf(GanttColors.Problem, 1.5), new Rect(left - 2, y + 4, right - left + 4, ROW - 8), 4, 4);
            }
        }

        // Today: a faint dotted line through the middle of its column.
        var tx = l.XOf(l.Today) + l.DayWidth / 2;
        if (tx >= 0 && tx <= l.Width)
        {
            ctx.DrawLine(new ImmutablePen(BrushOf(GanttColors.Today), 1, new ImmutableDashStyle([3, 3], 0)), new Point(tx, 0), new Point(tx, height));
        }
    }

    private static void DrawLinks(DrawingContext ctx, GanttLayout l)
    {
        var s = l.Schedule;
        var p = s.Project;
        const double ROW = GanttLayout.ROW_HEIGHT;
        var pen = PenOf(GanttColors.Link);
        var rowOf = new Dictionary<int, int>();
        for (var r = 0; r < p.Tasks.Count; r++) rowOf.TryAdd(p.Tasks[r].Id, r);
        for (var r = 0; r < p.Tasks.Count; r++)
        {
            var t = p.Tasks[r];
            var to = s[t.Id];
            foreach (var dep in t.Dependencies)
            {
                if (!rowOf.TryGetValue(dep.TaskId, out var fromRow) || dep.TaskId == t.Id) continue;
                var from = s[dep.TaskId];
                var x1 = from.IsMilestone ? l.XOf(from.Finish) + l.DayWidth / 2 + 6 : l.XOf(from.Finish) + l.DayWidth;
                var y1 = fromRow * ROW + ROW / 2;
                var x2 = to.IsMilestone ? l.XOf(to.Start) + l.DayWidth / 2 - 6 : l.XOf(to.Start);
                var y2 = r * ROW + ROW / 2;
                var path = new StreamGeometry();
                using (var g = path.Open())
                {
                    g.BeginFigure(new Point(x1, y1), false);
                    g.LineTo(new Point(x1 + 4, y1));
                    if (x2 >= x1 + 8)
                    {
                        g.LineTo(new Point(x1 + 4, y2));
                    }
                    else
                    {
                        // The successor starts before the predecessor's bar ends: go round.
                        var yMid = y2 > y1 ? r * ROW : (r + 1) * ROW;
                        g.LineTo(new Point(x1 + 4, yMid));
                        g.LineTo(new Point(x2 - 6, yMid));
                        g.LineTo(new Point(x2 - 6, y2));
                    }
                    g.LineTo(new Point(x2, y2));
                    g.EndFigure(false);
                }
                ctx.DrawGeometry(null, pen, path);
                var head = new StreamGeometry();
                using (var g = head.Open())
                {
                    g.BeginFigure(new Point(x2, y2), true);
                    g.LineTo(new Point(x2 - 5, y2 - 3.5));
                    g.LineTo(new Point(x2 - 5, y2 + 3.5));
                    g.EndFigure(true);
                }
                ctx.DrawGeometry(BrushOf(GanttColors.Link), null, head);
            }
        }
    }

    private static (int First, int Last) VisibleDays(GanttLayout l, double fromX, double toX)
    {
        var first = Math.Max(0, (int)Math.Floor(fromX / l.DayWidth));
        var last = double.IsPositiveInfinity(toX) ? l.Days - 1 : Math.Min(l.Days - 1, (int)Math.Ceiling(toX / l.DayWidth));
        return (first, last);
    }

    private static StreamGeometry Diamond(Point c, double r)
    {
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        g.BeginFigure(new Point(c.X, c.Y - r), true);
        g.LineTo(new Point(c.X + r, c.Y));
        g.LineTo(new Point(c.X, c.Y + r));
        g.LineTo(new Point(c.X - r, c.Y));
        g.EndFigure(true);
        return geometry;
    }

    /// <summary>A small tick starting at <paramref name="at"/> (its left end, centred vertically): done.</summary>
    private static void DrawTick(DrawingContext ctx, Point at)
    {
        var tick = new StreamGeometry();
        using (var g = tick.Open())
        {
            g.BeginFigure(at, false);
            g.LineTo(new Point(at.X + 3, at.Y + 3));
            g.LineTo(new Point(at.X + 9, at.Y - 4));
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, new ImmutablePen(BrushOf(GanttColors.Done), 2, null, PenLineCap.Round, PenLineJoin.Round), tick);
    }

    /// <summary>A dashed outline: a cancelled task.</summary>
    private static ImmutablePen Dashed(Color c) => new(BrushOf(c), 1.2, new ImmutableDashStyle([4 / 1.2, 3 / 1.2], 0));

    /// <summary>One line of text with its top-left at <paramref name="at"/> (or its top-centre with <paramref name="center"/>), cut with … past <paramref name="maxWidth"/>.</summary>
    public static void DrawText(DrawingContext ctx, string text, Point at, double size, Color? color = null,
        bool bold = false, bool center = false, double? maxWidth = null)
    {
        var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, bold ? Bold : Regular, size,
            BrushOf(color ?? GanttColors.Text))
        {
            MaxLineCount = 1,
        };
        if (maxWidth is { } w)
        {
            ft.MaxTextWidth = Math.Max(1, w);
            ft.Trimming = TextTrimming.CharacterEllipsis;
        }
        ctx.DrawText(ft, center ? new Point(at.X - ft.Width / 2, at.Y) : at);
    }
}
