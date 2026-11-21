using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Ganttly.App.Gantt;
using Ganttly.Engine;

namespace Ganttly.App.Tests;

public class StatusChartTests
{
    [AvaloniaFact]
    public void The_chart_Done_keeps_its_colour_and_gets_a_tick_Cancelled_is_an_outline_with_no_fill()
    {
        // Three 2-day tasks starting on a Monday, one per status.
        var p = new Project
        {
            Name = "P",
            Start = new DateOnly(2026, 11, 2),
            Tasks =
            [
                new ProjectTask { Id = 1, Name = "Open", DurationDays = 2 },
                new ProjectTask { Id = 2, Name = "Finished", DurationDays = 2, Status = WorkStatus.Done },
                new ProjectTask { Id = 3, Name = "Dropped", DurationDays = 2, Status = WorkStatus.Cancelled },
            ],
        };
        var layout = new GanttLayout(Scheduler.Compute(p), today: new DateOnly(2027, 1, 1));
        int w = (int)Math.Ceiling(layout.Width), h = (int)Math.Ceiling(layout.RowsHeight);
        using var bitmap = new RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96));
        using (var ctx = bitmap.CreateDrawingContext()) GanttRenderer.DrawBody(ctx, layout, layout.RowsHeight);
        var pixels = new byte[w * h * 4];
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, w, h), handle.AddrOfPinnedObject(), pixels.Length, w * 4);
        }
        finally
        {
            handle.Free();
        }
        var rgba = bitmap.Format == PixelFormats.Rgba8888;
        Color At(double x, double y)
        {
            var i = ((int)Math.Floor(y) * w + (int)Math.Floor(x)) * 4;
            return rgba
                ? Color.FromArgb(pixels[i + 3], pixels[i], pixels[i + 1], pixels[i + 2])
                : Color.FromArgb(pixels[i + 3], pixels[i + 2], pixels[i + 1], pixels[i]);
        }

        var s = layout.Schedule;
        double Mid(int id) => layout.XOf(s[id].Start) + layout.DayWidth / 2;
        static double RowY(int r) => r * GanttLayout.ROW_HEIGHT + GanttLayout.ROW_HEIGHT / 2;
        double End(int id) => layout.XOf(s[id].Finish) + layout.DayWidth;

        // Each top-level task starts a new colour.
        Assert.Equal(GanttColors.Palette[0], At(Mid(1), RowY(0) - 4));
        Assert.Equal(GanttColors.Palette[1], At(Mid(2), RowY(1) - 4)); // a done bar keeps its colour
        Assert.Equal(Colors.White, At(Mid(3), RowY(2) - 4)); // a cancelled bar has no fill

        bool TickNear(int row, int id)
        {
            for (var dx = 4.0; dx <= 14; dx++)
            {
                for (var dy = -5.0; dy <= 4; dy++)
                {
                    var c = At(End(id) + dx, RowY(row) + dy);
                    if (c.G > c.R + 50 && c.G > c.B + 50) return true; // green
                }
            }
            return false;
        }

        Assert.True(TickNear(1, 2), "done: a tick after the bar");
        Assert.False(TickNear(0, 1));
    }
}
