using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Ganttly.App.Gantt;

/// <summary>
/// The date header on screen. It stays pinned at the top of the chart and
/// follows the rows sideways: <see cref="OffsetX"/> is the rows' horizontal
/// scroll offset.
/// </summary>
public sealed class GanttHeaderView : Control
{
    private GanttLayout? layout;
    private double offsetX;

    public GanttHeaderView()
    {
        Height = GanttLayout.HEADER_HEIGHT;
        ClipToBounds = true;
    }

    public GanttLayout? Layout
    {
        get => layout;
        set
        {
            layout = value;
            InvalidateVisual();
        }
    }

    public double OffsetX
    {
        get => offsetX;
        set
        {
            if (offsetX.Equals(value)) return;
            offsetX = value;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.White, new Rect(Bounds.Size));
        if (layout is null) return;
        using (context.PushTransform(Matrix.CreateTranslation(-offsetX, 0)))
        {
            GanttRenderer.DrawHeader(context, layout, offsetX, offsetX + Bounds.Width);
        }
    }
}

/// <summary>The rows on screen, inside the chart's scroll viewer. Its size is the whole chart.</summary>
public sealed class GanttBodyView : Control
{
    private GanttLayout? layout;
    private int? selected;

    public GanttLayout? Layout
    {
        get => layout;
        set
        {
            layout = value;
            InvalidateVisual();
        }
    }

    public int? Selected
    {
        get => selected;
        set
        {
            if (selected == value) return;
            selected = value;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        if (layout is not null) GanttRenderer.DrawBody(context, layout, Bounds.Height, selected);
    }
}
