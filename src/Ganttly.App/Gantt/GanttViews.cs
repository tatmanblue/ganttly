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
    private GanttLayout? _layout;
    private double _offsetX;

    public GanttHeaderView()
    {
        Height = GanttLayout.HeaderHeight;
        ClipToBounds = true;
    }

    public GanttLayout? Layout
    {
        get => _layout;
        set
        {
            _layout = value;
            InvalidateVisual();
        }
    }

    public double OffsetX
    {
        get => _offsetX;
        set
        {
            if (_offsetX.Equals(value)) return;
            _offsetX = value;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.White, new Rect(Bounds.Size));
        if (_layout is null) return;
        using (context.PushTransform(Matrix.CreateTranslation(-_offsetX, 0)))
        {
            GanttRenderer.DrawHeader(context, _layout, _offsetX, _offsetX + Bounds.Width);
        }
    }
}

/// <summary>The rows on screen, inside the chart's scroll viewer. Its size is the whole chart.</summary>
public sealed class GanttBodyView : Control
{
    private GanttLayout? _layout;
    private int? _selected;

    public GanttLayout? Layout
    {
        get => _layout;
        set
        {
            _layout = value;
            InvalidateVisual();
        }
    }

    public int? Selected
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        if (_layout is not null) GanttRenderer.DrawBody(context, _layout, Bounds.Height, _selected);
    }
}
