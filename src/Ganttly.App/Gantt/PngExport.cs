using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Ganttly.Engine;
using Ganttly.Model;
using Ganttly.State;

namespace Ganttly.App.Gantt;

/// <summary>
/// The whole chart as a PNG, not just the part on screen: a title, a task table
/// (name, status, start, finish) and the chart, drawn by the same renderer as
/// the screen.
/// </summary>
public static partial class PngExport
{
    private const double TITLE_HEIGHT = 56, TABLE_WIDTH = 520, STATUS_X = TABLE_WIDTH - 250, PAD = 16;

    /// <summary>The image size in device-independent pixels.</summary>
    public static Size SizeOf(GanttLayout layout) =>
        new(PAD + TABLE_WIDTH + layout.Width + PAD, TITLE_HEIGHT + GanttLayout.HEADER_HEIGHT + layout.RowsHeight + PAD);

    /// <summary>The PNG file's bytes, at <paramref name="pixelRatio"/> pixels per point (2: sharp on high-DPI screens and in print).</summary>
    public static byte[] Render(GanttLayout layout, double pixelRatio = 2)
    {
        using var bitmap = RenderBitmap(layout, pixelRatio);
        using var stream = new MemoryStream();
        bitmap.Save(stream, PngBitmapEncoderOptions.Default);
        return stream.ToArray();
    }

    public static RenderTargetBitmap RenderBitmap(GanttLayout layout, double pixelRatio = 2)
    {
        var size = SizeOf(layout);
        var bitmap = new RenderTargetBitmap(
            new PixelSize((int)Math.Ceiling(size.Width * pixelRatio), (int)Math.Ceiling(size.Height * pixelRatio)),
            new Vector(96 * pixelRatio, 96 * pixelRatio));
        using (var ctx = bitmap.CreateDrawingContext())
        {
            Draw(ctx, layout, size);
        }
        return bitmap;
    }

    private static void Draw(DrawingContext c, GanttLayout layout, Size size)
    {
        var s = layout.Schedule;
        var p = s.Project;
        c.FillRectangle(Brushes.White, new Rect(size));

        // Title and dates.
        GanttRenderer.DrawText(c, p.Name, new Point(PAD, 12), 18, bold: true);
        var late = s.IsLate;
        var summary = $"{Day(s.Start)} – {Day(s.Finish)}";
        if (p.Deadline is { } deadline) summary += $"   ·   Deadline {Day(deadline)}{(late ? "  (late)" : "")}";
        GanttRenderer.DrawText(c, summary, new Point(PAD, 36), 11, late ? GanttColors.Deadline : GanttColors.Muted);

        // Task table.
        using (c.PushTransform(Matrix.CreateTranslation(PAD, TITLE_HEIGHT)))
        {
            GanttRenderer.DrawText(c, "Task", new Point(4, 26), 11, bold: true);
            GanttRenderer.DrawText(c, "Status", new Point(STATUS_X, 26), 11, bold: true);
            GanttRenderer.DrawText(c, "Start", new Point(TABLE_WIDTH - 150, 26), 11, bold: true);
            GanttRenderer.DrawText(c, "Finish", new Point(TABLE_WIDTH - 76, 26), 11, bold: true);
            var weekLine = new Pen(GanttColors.Brush(GanttColors.WeekLine));
            var gridLine = new Pen(GanttColors.Brush(GanttColors.GridLine));
            c.DrawLine(weekLine, new Point(0, GanttLayout.HEADER_HEIGHT - 0.5), new Point(TABLE_WIDTH, GanttLayout.HEADER_HEIGHT - 0.5));
            for (var r = 0; r < p.Tasks.Count; r++)
            {
                var t = p.Tasks[r];
                var d = s[t.Id];
                var y = GanttLayout.HEADER_HEIGHT + r * GanttLayout.ROW_HEIGHT;
                var indent = 4 + t.OutlineLevel * 14.0;
                var status = p.StatusAt(r);
                var nameColor = d.Problem is not null ? GanttColors.Problem : status == WorkStatus.Cancelled ? GanttColors.Muted : GanttColors.Text;
                GanttRenderer.DrawText(c, t.Name, new Point(indent, y + 7), 11, nameColor, bold: d.IsSummary, maxWidth: STATUS_X - 10 - indent);
                GanttRenderer.DrawText(c, status.Label(), new Point(STATUS_X, y + 7), 11, GanttColors.ForStatus(status), bold: d.IsSummary);
                GanttRenderer.DrawText(c, Day(d.Start), new Point(TABLE_WIDTH - 150, y + 7), 11, bold: d.IsSummary);
                GanttRenderer.DrawText(c, Day(d.Finish), new Point(TABLE_WIDTH - 76, y + 7), 11, bold: d.IsSummary);
                c.DrawLine(gridLine, new Point(0, y + GanttLayout.ROW_HEIGHT - 0.5), new Point(TABLE_WIDTH, y + GanttLayout.ROW_HEIGHT - 0.5));
            }
        }

        // Chart.
        using (c.PushTransform(Matrix.CreateTranslation(PAD + TABLE_WIDTH, TITLE_HEIGHT)))
        {
            GanttRenderer.DrawHeader(c, layout);
        }
        using (c.PushTransform(Matrix.CreateTranslation(PAD + TABLE_WIDTH, TITLE_HEIGHT + GanttLayout.HEADER_HEIGHT)))
        {
            GanttRenderer.DrawBody(c, layout, layout.RowsHeight);
        }
    }

    private static string Day(DateOnly d) => DayText.Format(d);

    /// <summary>A file name for the project: its name without characters a file name can't have.</summary>
    public static string SafeName(Schedule s) => SafeName(s.Project.Name);

    public static string SafeName(string name)
    {
        var safe = Spaces().Replace(Unsafe().Replace(name, ""), " ").Trim();
        return safe.Length == 0 ? "project" : safe;
    }

    [GeneratedRegex(@"[^\w\- ]")]
    private static partial Regex Unsafe();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();
}
