using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Rendering;
using Ganttly.App.Gantt;

namespace Ganttly.App.Grid;

/// <summary>
/// A thin strip that shows a line and the resize cursor, and reports a sideways
/// drag: <see cref="Drag"/> gets the value <see cref="Start"/> returned when the
/// drag began and how far the pointer has moved since the button went down. The
/// line darkens while the pointer is over it or dragging.
/// </summary>
public sealed class ResizeHandle : Control, ICustomHitTest
{
    private double _start, _downX;
    private bool _hover, _dragging;

    public ResizeHandle()
    {
        Cursor = new Cursor(StandardCursorType.SizeWestEast);
    }

    public required Func<double> Start { get; init; }
    public required Action<double, double> Drag { get; init; }
    public Action? End { get; init; }
    public Action? DoubleClick { get; init; }

    /// <summary>Where the line sits across the strip.</summary>
    public HorizontalAlignment LineAt { get; init; } = HorizontalAlignment.Center;

    /// <summary>Space above and below the line.</summary>
    public double LineInset { get; init; }

    public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        _hover = true;
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hover = false;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        e.Handled = true;
        if (e.ClickCount >= 2)
        {
            DoubleClick?.Invoke();
            return;
        }
        _start = Start();
        _downX = e.GetPosition(null).X;
        _dragging = true;
        e.Pointer.Capture(this);
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragging) Drag(_start, e.GetPosition(null).X - _downX);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_dragging) return;
        _dragging = false;
        e.Pointer.Capture(null);
        InvalidateVisual();
        End?.Invoke();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragging = false;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var active = _hover || _dragging;
        var width = active ? 2 : 1;
        var x = LineAt == HorizontalAlignment.Right ? Bounds.Width - width : (Bounds.Width - width) / 2;
        var color = active ? GanttColors.Muted : GanttColors.WeekLine;
        context.FillRectangle(GanttColors.Brush(color), new Rect(x, LineInset, width, Math.Max(0, Bounds.Height - 2 * LineInset)));
    }
}
