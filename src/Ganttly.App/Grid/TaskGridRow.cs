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
    private readonly MaterialIcon icon = new() { Width = 14, Height = 14 };
    private readonly TextBlock text = new() { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };

    public StatusLabel(WorkStatus status = WorkStatus.NotStarted)
    {
        Orientation = Orientation.Horizontal;
        Spacing = 5;
        VerticalAlignment = VerticalAlignment.Center;
        Children.Add(icon);
        Children.Add(text);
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
        icon.Kind = Icon(status);
        icon.Foreground = brush;
        text.Text = status.Label();
        text.Foreground = brush;
        text.FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal;
    }
}

/// <summary>
/// One editable row; the height matches the chart's rows. A row belongs to one
/// task (by id) and is updated in place after every edit, so a cell being
/// edited keeps its focus.
/// </summary>
public sealed class TaskGridRow : Border
{
    private readonly ProjectController projController;
    private readonly Dictionary<GridColumn, Panel> cells = [];
    private readonly TextBlock idText = new() { FontSize = 12, Foreground = GanttColors.Brush(GanttColors.Muted), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
    private readonly Control indent = new();
    private readonly MaterialIcon problemIcon = new() { Kind = MaterialIconKind.AlertCircleOutline, Width = 15, Height = 15, Foreground = GanttColors.Brush(GanttColors.Problem) };
    private readonly MaterialIcon milestoneIcon = new() { Kind = MaterialIconKind.TriangleOutline, Width = 13, Height = 13, Foreground = GanttColors.Brush(GanttColors.Muted) };
    private readonly EditCell nameEdit, daysEdit, startEdit, linksEdit;
    private readonly TextBlock strike = new() { FontSize = 13, Foreground = Brushes.Transparent, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 0, 0) };
    private readonly StatusLabel summaryStatus = new() { Margin = new Thickness(6, 0) };
    private readonly StatusLabel statusLabel = new();
    private readonly Button statusButton;
    private readonly TextBlock summaryDays = ReadOnly(right: true);
    private readonly TextBlock summaryStart = ReadOnly();
    private readonly MaterialIcon pinIcon = new() { Kind = MaterialIconKind.Pin, Width = 12, Height = 12, Foreground = GanttColors.Brush(GanttColors.Muted), Margin = new Thickness(0, 0, 4, 0) };
    private readonly Panel startPanel;
    private readonly TextBlock finishText = ReadOnly();
    private int rowIndex;

    public TaskGridRow(ProjectController controller, int taskId)
    {
        projController = controller;
        TaskId = taskId;
        Height = GanttLayout.ROW_HEIGHT;
        BorderBrush = GanttColors.Brush(GanttColors.GridLine);
        BorderThickness = new Thickness(0, 0, 0, 1);
        Background = Brushes.Transparent;
        ToolTip.SetTip(pinIcon, "Pinned start. Clear the date to unpin.");
        ToolTip.SetShowDelay(problemIcon, 200);

        nameEdit = new EditCell { Name = $"name-{taskId}", OnFocus = SelectMe, OnCommit = CommitName };
        daysEdit = new EditCell { Name = $"days-{taskId}", OnFocus = SelectMe, OnCommit = CommitDays, DigitsOnly = true, TextAlignment = TextAlignment.Right };
        startEdit = new EditCell { Name = $"start-{taskId}", OnFocus = SelectMe, OnCommit = CommitStart };
        linksEdit = new EditCell { Name = $"links-{taskId}", OnFocus = SelectMe, OnCommit = CommitLinks };
        nameEdit.TextChanged += (_, _) => strike.Text = nameEdit.Text;

        var statusMenu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        foreach (var s in Enum.GetValues<WorkStatus>())
        {
            var item = new MenuItem { Header = new StatusLabel(s), Name = $"status-{taskId}-{s}" };
            item.Click += (_, _) => Update(x => x.Status == s ? x : x with { Status = s });
            statusMenu.Items.Add(item);
        }
        statusMenu.Opened += (_, _) => SelectMe();
        statusButton = new Button
        {
            Name = $"status-{taskId}",
            Classes = { "cellbutton" },
            Content = statusLabel,
            Flyout = statusMenu,
        };

        var nameCell = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(indent, Dock.Left);
        DockPanel.SetDock(problemIcon, Dock.Left);
        DockPanel.SetDock(milestoneIcon, Dock.Left);
        nameCell.Children.Add(indent);
        nameCell.Children.Add(problemIcon);
        nameCell.Children.Add(milestoneIcon);
        nameCell.Children.Add(new Panel { Children = { nameEdit, strike } });

        startPanel = new DockPanel { Children = { pinIcon, startEdit } };
        DockPanel.SetDock(pinIcon, Dock.Right);

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        Cell(GridColumn.Id, idText);
        Cell(GridColumn.Name, nameCell);
        Cell(GridColumn.Status, summaryStatus, statusButton);
        Cell(GridColumn.Days, summaryDays, daysEdit);
        Cell(GridColumn.Start, summaryStart, startPanel);
        Cell(GridColumn.Finish, finishText);
        Cell(GridColumn.Links, linksEdit);
        Child = row;

        // A click anywhere on the row selects it (before a cell takes focus).
        AddHandler(PointerPressedEvent, (_, _) => SelectMe(), RoutingStrategies.Tunnel, handledEventsToo: true);

        void Cell(GridColumn col, params Control[] content)
        {
            var panel = new Panel { ClipToBounds = true };
            panel.Children.AddRange(content);
            cells[col] = panel;
            row.Children.Add(panel);
        }
    }

    public int TaskId { get; }

    /// <summary>True when the name is struck through (a cancelled task).</summary>
    internal bool ShowsStrikethrough => strike.IsVisible;

    /// <summary>The cells that edit text, for tests and for committing an edit in progress.</summary>
    public IEnumerable<EditCell> EditCells => [nameEdit, daysEdit, startEdit, linksEdit];

    private static TextBlock ReadOnly(bool right = false) => new()
    {
        FontSize = 13,
        Foreground = GanttColors.Brush(GanttColors.Text),
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left,
        Margin = new Thickness(6, 0),
    };

    private void SelectMe() => projController.Select(rowIndex);

    private void Update(Func<ProjectTask, ProjectTask> change) => projController.UpdateTask(rowIndex, change);

    /// <summary>Shows the task now at row <paramref name="index"/>, with the given column widths.</summary>
    public void Refresh(int index, GridColumns columns)
    {
        rowIndex = index;
        var p = projController.Project;
        var t = p.Tasks[index];
        var d = projController.Schedule[t.Id];
        var summary = d.IsSummary;
        var weight = summary ? FontWeight.SemiBold : FontWeight.Normal;
        var pinned = t.StartNoEarlierThan is not null;
        var status = p.StatusAt(index);

        foreach (var (col, cell) in cells) cell.Width = columns[col];
        Background = projController.Selected == index ? GanttColors.Brush(GanttColors.Selected) : Brushes.Transparent;

        idText.Text = t.Id.ToString(CultureInfo.InvariantCulture);

        indent.Width = 6 + t.OutlineLevel * 16.0;
        problemIcon.IsVisible = d.Problem is not null;
        ToolTip.SetTip(problemIcon, d.Problem);
        milestoneIcon.IsVisible = d.IsMilestone;
        nameEdit.Value = t.Name;
        nameEdit.FontWeight = weight;
        var cancelled = status == WorkStatus.Cancelled;
        nameEdit.Foreground = GanttColors.Brush(cancelled ? GanttColors.Muted : GanttColors.Text);
        // A cancelled task's name is struck through: a transparent copy of the text with only its line showing.
        strike.IsVisible = cancelled;
        strike.FontWeight = weight;
        strike.TextDecorations = cancelled
            ? [new TextDecoration { Location = TextDecorationLocation.Strikethrough, Stroke = GanttColors.Brush(GanttColors.Muted), StrokeThickness = 1 }]
            : null;

        summaryStatus.IsVisible = summary;
        summaryStatus.Set(status, bold: true);
        statusButton.IsVisible = !summary;
        statusLabel.Set(status);

        summaryDays.IsVisible = summary;
        summaryDays.Text = projController.Schedule.Calendar.WorkdaysBetween(d.Start, d.Finish).ToString(CultureInfo.InvariantCulture);
        summaryDays.FontWeight = weight;
        summaryDays.Foreground = GanttColors.Brush(GanttColors.Muted);
        daysEdit.IsVisible = !summary;
        daysEdit.Value = t.DurationDays.ToString(CultureInfo.InvariantCulture);

        summaryStart.IsVisible = summary;
        summaryStart.Text = DayText.Format(d.Start);
        summaryStart.FontWeight = weight;
        startPanel.IsVisible = !summary;
        startEdit.Value = DayText.Format(d.Start);
        startEdit.Foreground = GanttColors.Brush(pinned ? GanttColors.Accent : GanttColors.Text);
        pinIcon.IsVisible = pinned;

        finishText.Text = DayText.Format(d.Finish);
        finishText.FontWeight = weight;

        linksEdit.Value = DependencyText.Format(t.Dependencies);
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
        var t = projController.Project.Tasks[rowIndex];
        if (s.Trim().Length == 0)
        {
            Update(x => x.StartNoEarlierThan is null ? x : x with { StartNoEarlierThan = null });
            return true;
        }
        if (DayText.Parse(s, projController.Project.Start) is not { } date) return false;
        if (date == projController.Schedule[t.Id].Start && t.StartNoEarlierThan is null) return true; // unchanged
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
