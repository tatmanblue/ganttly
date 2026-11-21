using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Ganttly.App.Gantt;

namespace Ganttly.App.Grid;

/// <summary>
/// The grid's column titles. Drag a title's right edge to resize its column;
/// double-click anywhere on a title to give the column its default width.
/// </summary>
public sealed class TaskGridHeader : Border
{
    private readonly Dictionary<GridColumn, Panel> _cells = [];
    private GridColumns _columns = GridColumns.Defaults;

    /// <param name="resize">Called while dragging, and on a double-click, with the column's new width.</param>
    /// <param name="resizeEnd">Called when a drag or a double-click is done, to save the widths.</param>
    public TaskGridHeader(Action<GridColumn, double> resize, Action resizeEnd)
    {
        Height = GanttLayout.HeaderHeight;
        BorderBrush = GanttColors.Brush(GanttColors.WeekLine);
        BorderThickness = new Thickness(0, 0, 0, 1);
        Background = Brushes.White;
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        Add(GridColumn.Id, "#", right: true);
        Add(GridColumn.Name, "Task");
        Add(GridColumn.Status, "Status", tip: "Not started, started, done or cancelled. A summary's status comes from the tasks under it.");
        Add(GridColumn.Days, "Days", right: true, tip: "Working days. 0 makes a milestone.");
        Add(GridColumn.Start, "Start", tip: "Type a date to pin the start (start no earlier than). Clear it to unpin.");
        Add(GridColumn.Finish, "Finish");
        Add(GridColumn.Links, "After", tip: "Predecessor task numbers, e.g. \"2, 5+3\" (5 plus 3 working days).");
        Child = row;

        void Add(GridColumn col, string text, bool right = false, string? tip = null)
        {
            var title = new TextBlock
            {
                Text = text,
                FontSize = 12,
                FontWeight = FontWeight.SemiBold,
                Foreground = GanttColors.Brush(GanttColors.Text),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                Margin = new Thickness(6, 0, 6, 8),
            };
            if (tip is not null) ToolTip.SetTip(title, tip);
            var cell = new Panel { Name = $"header-{GridColumns.Key(col)}", Background = Brushes.Transparent, Children = { title } };
            if (GridColumns.Resizable(col))
            {
                void Reset()
                {
                    resize(col, GridColumns.Defaults[col]);
                    resizeEnd();
                }
                cell.Children.Add(new ResizeHandle
                {
                    Name = $"resize-{GridColumns.Key(col)}",
                    Width = 6,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    LineAt = HorizontalAlignment.Right,
                    LineInset = 10,
                    Start = () => _columns[col],
                    Drag = (start, dx) =>
                    {
                        // Shrinking is always allowed; growing stops where the chart would get too narrow.
                        double now = _columns[col], want = start + dx, cap = now + MaxGrowth;
                        resize(col, want <= now || want <= cap ? want : Math.Max(cap, now));
                    },
                    End = resizeEnd,
                    DoubleClick = Reset,
                });
                cell.PointerPressed += (_, e) =>
                {
                    if (e.ClickCount < 2 || !e.GetCurrentPoint(cell).Properties.IsLeftButtonPressed) return;
                    e.Handled = true;
                    Reset();
                };
            }
            _cells[col] = cell;
            row.Children.Add(cell);
        }
    }

    /// <summary>How much wider all the columns together may get (the chart needs the rest).</summary>
    public double MaxGrowth { get; set; } = double.PositiveInfinity;

    public GridColumns Columns
    {
        get => _columns;
        set
        {
            _columns = value;
            foreach (var (col, cell) in _cells) cell.Width = value[col];
        }
    }
}
