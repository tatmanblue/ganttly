using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Ganttly.App.Gantt;
using Ganttly.Model;
using Ganttly.State;
using Material.Icons;
using Material.Icons.Avalonia;

namespace Ganttly.App.Grid;

/// <summary>A status as an icon and its name, in the status's colour.</summary>
public sealed class StatusLabel : StackPanel
{
    private readonly MaterialIcon _icon = new() { Width = 14, Height = 14 };
    private readonly TextBlock _text = new() { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };

    public StatusLabel(WorkStatus status = WorkStatus.NotStarted)
    {
        Orientation = Orientation.Horizontal;
        Spacing = 5;
        VerticalAlignment = VerticalAlignment.Center;
        Children.Add(_icon);
        Children.Add(_text);
        Set(status);
    }

    public WorkStatus Status { get; private set; }

    public static MaterialIconKind Icon(WorkStatus s) => s switch
    {
        WorkStatus.Started => MaterialIconKind.PlayCircleOutline,
        WorkStatus.Done => MaterialIconKind.CheckCircleOutline,
        WorkStatus.Cancelled => MaterialIconKind.Cancel,
        _ => MaterialIconKind.RadioboxBlank,
    };

    public void Set(WorkStatus status, bool bold = false)
    {
        Status = status;
        var brush = GanttColors.Brush(GanttColors.ForStatus(status));
        _icon.Kind = Icon(status);
        _icon.Foreground = brush;
        _text.Text = status.Label();
        _text.Foreground = brush;
        _text.FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal;
    }
}

/// <summary>
/// One editable row; the height matches the chart's rows. A row belongs to one
/// task (by id) and is updated in place after every edit, so a cell being
/// edited keeps its focus.
/// </summary>
public sealed class TaskGridRow : Border
{
    private readonly ProjectController _c;
    private readonly Dictionary<GridColumn, Panel> _cells = [];
    private readonly TextBlock _id = new() { FontSize = 12, Foreground = GanttColors.Brush(GanttColors.Muted), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
    private readonly Control _indent = new();
    private readonly MaterialIcon _problem = new() { Kind = MaterialIconKind.AlertCircleOutline, Width = 15, Height = 15, Foreground = GanttColors.Brush(GanttColors.Problem) };
    private readonly MaterialIcon _milestone = new() { Kind = MaterialIconKind.TriangleOutline, Width = 13, Height = 13, Foreground = GanttColors.Brush(GanttColors.Muted) };
    private readonly EditCell _name, _days, _start, _links;
    private readonly TextBlock _strike = new() { FontSize = 13, Foreground = Brushes.Transparent, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 0, 0) };
    private readonly StatusLabel _summaryStatus = new() { Margin = new Thickness(6, 0) };
    private readonly StatusLabel _statusLabel = new();
    private readonly Button _status;
    private readonly TextBlock _summaryDays = ReadOnly(right: true);
    private readonly TextBlock _summaryStart = ReadOnly();
    private readonly MaterialIcon _pin = new() { Kind = MaterialIconKind.Pin, Width = 12, Height = 12, Foreground = GanttColors.Brush(GanttColors.Muted), Margin = new Thickness(0, 0, 4, 0) };
    private readonly Panel _startEdit;
    private readonly TextBlock _finish = ReadOnly();
    private int _index;

    public TaskGridRow(ProjectController controller, int taskId)
    {
        _c = controller;
        TaskId = taskId;
        Height = GanttLayout.RowHeight;
        BorderBrush = GanttColors.Brush(GanttColors.GridLine);
        BorderThickness = new Thickness(0, 0, 0, 1);
        Background = Brushes.Transparent;
        ToolTip.SetTip(_pin, "Pinned start. Clear the date to unpin.");
        ToolTip.SetShowDelay(_problem, 200);

        _name = new EditCell { Name = $"name-{taskId}", OnFocus = SelectMe, OnCommit = CommitName };
        _days = new EditCell { Name = $"days-{taskId}", OnFocus = SelectMe, OnCommit = CommitDays, DigitsOnly = true, TextAlignment = TextAlignment.Right };
        _start = new EditCell { Name = $"start-{taskId}", OnFocus = SelectMe, OnCommit = CommitStart };
        _links = new EditCell { Name = $"links-{taskId}", OnFocus = SelectMe, OnCommit = CommitLinks };
        _name.TextChanged += (_, _) => _strike.Text = _name.Text;

        var statusMenu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        foreach (var s in Enum.GetValues<WorkStatus>())
        {
            var item = new MenuItem { Header = new StatusLabel(s), Name = $"status-{taskId}-{s}" };
            item.Click += (_, _) => Update(x => x.Status == s ? x : x with { Status = s });
            statusMenu.Items.Add(item);
        }
        statusMenu.Opened += (_, _) => SelectMe();
        _status = new Button
        {
            Name = $"status-{taskId}",
            Classes = { "cellbutton" },
            Content = _statusLabel,
            Flyout = statusMenu,
        };

        var nameCell = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_indent, Dock.Left);
        DockPanel.SetDock(_problem, Dock.Left);
        DockPanel.SetDock(_milestone, Dock.Left);
        nameCell.Children.Add(_indent);
        nameCell.Children.Add(_problem);
        nameCell.Children.Add(_milestone);
        nameCell.Children.Add(new Panel { Children = { _name, _strike } });

        _startEdit = new DockPanel { Children = { _pin, _start } };
        DockPanel.SetDock(_pin, Dock.Right);

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        Cell(GridColumn.Id, _id);
        Cell(GridColumn.Name, nameCell);
        Cell(GridColumn.Status, _summaryStatus, _status);
        Cell(GridColumn.Days, _summaryDays, _days);
        Cell(GridColumn.Start, _summaryStart, _startEdit);
        Cell(GridColumn.Finish, _finish);
        Cell(GridColumn.Links, _links);
        Child = row;

        // A click anywhere on the row selects it (before a cell takes focus).
        AddHandler(PointerPressedEvent, (_, _) => SelectMe(), RoutingStrategies.Tunnel, handledEventsToo: true);

        void Cell(GridColumn col, params Control[] content)
        {
            var panel = new Panel { ClipToBounds = true };
            panel.Children.AddRange(content);
            _cells[col] = panel;
            row.Children.Add(panel);
        }
    }

    public int TaskId { get; }

    /// <summary>True when the name is struck through (a cancelled task).</summary>
    internal bool ShowsStrikethrough => _strike.IsVisible;

    /// <summary>The cells that edit text, for tests and for committing an edit in progress.</summary>
    public IEnumerable<EditCell> EditCells => [_name, _days, _start, _links];

    private static TextBlock ReadOnly(bool right = false) => new()
    {
        FontSize = 13,
        Foreground = GanttColors.Brush(GanttColors.Text),
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left,
        Margin = new Thickness(6, 0),
    };

    private void SelectMe() => _c.Select(_index);

    private void Update(Func<ProjectTask, ProjectTask> change) => _c.UpdateTask(_index, change);

    /// <summary>Shows the task now at row <paramref name="index"/>, with the given column widths.</summary>
    public void Refresh(int index, GridColumns columns)
    {
        _index = index;
        var p = _c.Project;
        var t = p.Tasks[index];
        var d = _c.Schedule[t.Id];
        var summary = d.IsSummary;
        var weight = summary ? FontWeight.SemiBold : FontWeight.Normal;
        var pinned = t.StartNoEarlierThan is not null;
        var status = p.StatusAt(index);

        foreach (var (col, cell) in _cells) cell.Width = columns[col];
        Background = _c.Selected == index ? GanttColors.Brush(GanttColors.Selected) : Brushes.Transparent;

        _id.Text = t.Id.ToString(CultureInfo.InvariantCulture);

        _indent.Width = 6 + t.OutlineLevel * 16.0;
        _problem.IsVisible = d.Problem is not null;
        ToolTip.SetTip(_problem, d.Problem);
        _milestone.IsVisible = d.IsMilestone;
        _name.Value = t.Name;
        _name.FontWeight = weight;
        var cancelled = status == WorkStatus.Cancelled;
        _name.Foreground = GanttColors.Brush(cancelled ? GanttColors.Muted : GanttColors.Text);
        // A cancelled task's name is struck through: a transparent copy of the text with only its line showing.
        _strike.IsVisible = cancelled;
        _strike.FontWeight = weight;
        _strike.TextDecorations = cancelled
            ? [new TextDecoration { Location = TextDecorationLocation.Strikethrough, Stroke = GanttColors.Brush(GanttColors.Muted), StrokeThickness = 1 }]
            : null;

        _summaryStatus.IsVisible = summary;
        _summaryStatus.Set(status, bold: true);
        _status.IsVisible = !summary;
        _statusLabel.Set(status);

        _summaryDays.IsVisible = summary;
        _summaryDays.Text = _c.Schedule.Calendar.WorkdaysBetween(d.Start, d.Finish).ToString(CultureInfo.InvariantCulture);
        _summaryDays.FontWeight = weight;
        _summaryDays.Foreground = GanttColors.Brush(GanttColors.Muted);
        _days.IsVisible = !summary;
        _days.Value = t.DurationDays.ToString(CultureInfo.InvariantCulture);

        _summaryStart.IsVisible = summary;
        _summaryStart.Text = DayText.Format(d.Start);
        _summaryStart.FontWeight = weight;
        _startEdit.IsVisible = !summary;
        _start.Value = DayText.Format(d.Start);
        _start.Foreground = GanttColors.Brush(pinned ? GanttColors.Accent : GanttColors.Text);
        _pin.IsVisible = pinned;

        _finish.Text = DayText.Format(d.Finish);
        _finish.FontWeight = weight;

        _links.Value = DependencyText.Format(t.Dependencies);
    }

    private bool CommitName(string s)
    {
        var name = s.Trim();
        if (name.Length == 0) return false;
        Update(x => x.Name == name ? x : x with { Name = name });
        return true;
    }

    private bool CommitDays(string s)
    {
        if (!int.TryParse(s.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n > 9999) return false;
        Update(x => x.DurationDays == n ? x : x with { DurationDays = n });
        return true;
    }

    private bool CommitStart(string s)
    {
        var t = _c.Project.Tasks[_index];
        if (s.Trim().Length == 0)
        {
            Update(x => x.StartNoEarlierThan is null ? x : x with { StartNoEarlierThan = null });
            return true;
        }
        if (DayText.Parse(s, _c.Project.Start) is not { } date) return false;
        if (date == _c.Schedule[t.Id].Start && t.StartNoEarlierThan is null) return true; // unchanged
        Update(x => x with { StartNoEarlierThan = date });
        return true;
    }

    private bool CommitLinks(string s)
    {
        if (DependencyText.Parse(s) is not { } deps) return false;
        Update(x => x.Dependencies.SequenceEqual(deps) ? x : x with { Dependencies = [.. deps] });
        return true;
    }
}
