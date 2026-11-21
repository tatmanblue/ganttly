using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Ganttly.App.Dialogs;
using Ganttly.App.Gantt;
using Ganttly.App.Grid;
using Ganttly.IO;
using Ganttly.State;
using Material.Icons;
using Material.Icons.Avalonia;

namespace Ganttly.App.Views;

/// <summary>
/// The main window: toolbar, project summary, task grid and Gantt chart. Every
/// change to the project redraws the grid and the chart from the controller,
/// so the two never disagree.
/// </summary>
public sealed class MainWindow : Window
{
    private const double MIN_CHART_WIDTH = 200, MIN_GRID_WIDTH = 120, DIVIDER_WIDTH = 5;
    private const double MIN_DAY_WIDTH = 4, MAX_DAY_WIDTH = 64;
    private const double BOTTOM_ROOM = GanttLayout.ROW_HEIGHT * 4;

    private static readonly bool Mac = OperatingSystem.IsMacOS();
    private static readonly string Mod = Mac ? "⌘" : "Ctrl+";
    private static readonly KeyModifiers CommandKey = Mac ? KeyModifiers.Meta : KeyModifiers.Control;

    private readonly ProjectController projController;
    private readonly AppSettings? settings;
    private readonly string? startupNotice;
    private readonly FileActions files;

    // The grid's column widths, and the grid's width set with the divider
    // (null: as wide as its columns). Both are kept in the settings.
    private GridColumns columns;
    private double? gridWidth;
    // The grid's width and its limits in the last layout, for the divider drag.
    private double paneWidth, paneMin, paneMax;

    /// <summary>Zoom: pixels per day. 100% is <see cref="GanttLayout.DEFAULT_DAY_WIDTH"/>.</summary>
    private double dayWidth = GanttLayout.DEFAULT_DAY_WIDTH;

    private GanttLayout layout;
    private bool syncing, closeConfirmed;
    private WindowNotificationManager? notifications;

    // Toolbar.
    private readonly Button undoButton, redoButton, indentButton, outdentButton, moveUpButton, moveDownButton, deleteButton;
    private readonly Button zoomLabel;
    private readonly TextBlock fileLabel = new() { FontSize = 12, Foreground = GanttColors.Brush(GanttColors.Muted), VerticalAlignment = VerticalAlignment.Center, Name = "file-label" };
    private readonly StackPanel summary = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 10), Spacing = 0, Name = "summary" };

    // Grid, divider and chart.
    private readonly Avalonia.Controls.Grid mainArea = new() { ColumnDefinitions = new ColumnDefinitions($"Auto,{DIVIDER_WIDTH},*") };
    private readonly ScrollViewer gridHScroll;
    private readonly DockPanel gridContent = new();
    private readonly TaskGridHeader gridHeader;
    private readonly ScrollViewer gridScroll;
    private readonly StackPanel rowsPanel = new();
    private readonly List<TaskGridRow> rows = [];
    private readonly GanttHeaderView chartHeader = new() { Name = "chart-header" };
    private readonly ScrollViewer chartScroll;
    private readonly GanttBodyView chartBody = new() { Name = "chart-body", HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Focusable = true, FocusAdorner = null };

    public MainWindow(ProjectController controller, AppSettings? settings = null, string? startupNotice = null)
    {
        projController = controller;
        this.settings = settings;
        this.startupNotice = startupNotice;
        files = new FileActions(this, controller, settings, Notify);
        columns = GridColumns.FromJson(settings?.GridColumns);
        gridWidth = settings?.GridWidth;
        layout = new GanttLayout(controller.Schedule, dayWidth);

        Title = "Ganttly";
        Width = 1440;
        Height = 860;
        MinWidth = 640;
        MinHeight = 400;
        Background = Brushes.White;

        // ---- toolbar ----
        Button Tool(string name, MaterialIconKind icon, string tip, Action onClick)
        {
            var b = new Button { Name = name, Classes = { "tool" }, Content = new MaterialIcon { Kind = icon, Width = 20, Height = 20 } };
            ToolTip.SetTip(b, tip);
            b.Click += (_, _) => onClick();
            return b;
        }
        static Control Gap() => new Border { Width = 1, Height = 24, Margin = new Thickness(6, 0), Background = GanttColors.Brush(GanttColors.WeekLine) };
        int Sel() => projController.Selected ?? -1;

        undoButton = Tool("undo", MaterialIconKind.Undo, $"Undo ({Mod}Z)", projController.Undo);
        redoButton = Tool("redo", MaterialIconKind.Redo, $"Redo ({Mod}⇧Z)", projController.Redo);
        indentButton = Tool("indent", MaterialIconKind.FormatIndentIncrease, $"Indent ({Mod}])", () => projController.Indent(Sel()));
        outdentButton = Tool("outdent", MaterialIconKind.FormatIndentDecrease, $"Outdent ({Mod}[)", () => projController.Outdent(Sel()));
        moveUpButton = Tool("move-up", MaterialIconKind.ArrowUp, $"Move up ({Mod}⇧↑)", () => projController.MoveUp(Sel()));
        moveDownButton = Tool("move-down", MaterialIconKind.ArrowDown, $"Move down ({Mod}⇧↓)", () => projController.MoveDown(Sel()));
        deleteButton = Tool("delete", MaterialIconKind.DeleteOutline, $"Delete task ({Mod}⌫)", () => projController.DeleteTask(Sel()));
        zoomLabel = new Button { Name = "zoom-label", Classes = { "tool" }, MinWidth = 52, Content = "100%", HorizontalContentAlignment = HorizontalAlignment.Center };
        ToolTip.SetTip(zoomLabel, $"Zoom. Click for 100% ({Mod}0).");
        zoomLabel.Click += (_, _) => SetDayWidth(GanttLayout.DEFAULT_DAY_WIDTH);

        var tools = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            Children =
            {
                Tool("new", MaterialIconKind.FileDocumentPlusOutline, $"New project ({Mod}N)", () => Run(files.NewProject)),
                Tool("open", MaterialIconKind.FolderOpenOutline, $"Open ({Mod}O)", () => Run(files.Open)),
                Tool("save", MaterialIconKind.ContentSaveOutline, $"Save ({Mod}S)", () => Run(files.Save)),
                Tool("save-as", MaterialIconKind.ContentSaveEditOutline, $"Save as ({Mod}⇧S)", () => Run(files.SaveAs)),
                Tool("export", MaterialIconKind.ImageOutline, $"Export chart as PNG ({Mod}E)", () => Run(() => files.ExportPng(dayWidth))),
                Gap(),
                undoButton,
                redoButton,
                Gap(),
                Tool("add", MaterialIconKind.Plus, $"Add task below ({Mod}Enter)", () => projController.AddTask(projController.Selected)),
                indentButton,
                outdentButton,
                moveUpButton,
                moveDownButton,
                deleteButton,
                Gap(),
                Tool("zoom-out", MaterialIconKind.MagnifyMinusOutline, $"Zoom out ({Mod}- or {Mod}scroll)", () => Zoom(0.8)),
                zoomLabel,
                Tool("zoom-in", MaterialIconKind.MagnifyPlusOutline, $"Zoom in ({Mod}= or {Mod}scroll)", () => Zoom(1.25)),
                Tool("fit", MaterialIconKind.FitToScreenOutline, "Fit the whole plan in the window", Fit),
                Tool("today", MaterialIconKind.CalendarToday, "Scroll to today", ScrollToToday),
                Gap(),
                Tool("settings", MaterialIconKind.Tune, "Project settings", () => Run(() => new ProjectSettingsDialog(projController).ShowDialog(this))),
            },
        };
        DockPanel.SetDock(fileLabel, Dock.Right);
        fileLabel.Margin = new Thickness(8, 0);
        var toolbar = new Border
        {
            Background = GanttColors.Brush(Color.FromUInt32(0xFFF4F4F8)),
            Padding = new Thickness(8, 4),
            Child = new DockPanel { Children = { fileLabel, tools } },
        };

        // ---- grid ----
        gridHeader = new TaskGridHeader(ResizeColumn, SaveGrid) { Columns = columns };
        gridScroll = new ScrollViewer
        {
            Name = "grid-scroll",
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            Content = new StackPanel
            {
                Children =
                {
                    rowsPanel,
                    AddTaskRow(),
                    new Control { Height = GanttLayout.ROW_HEIGHT * 3 },
                },
            },
        };
        DockPanel.SetDock(gridHeader, Dock.Top);
        gridContent.Children.Add(gridHeader);
        gridContent.Children.Add(gridScroll);
        gridContent.HorizontalAlignment = HorizontalAlignment.Left;
        gridHScroll = new ScrollViewer
        {
            Name = "grid-hscroll",
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            AllowAutoHide = false,
            Content = gridContent,
        };

        // Drag to give the grid or the chart more room; double-click to fit the columns.
        var divider = new ResizeHandle
        {
            Name = "grid-divider",
            Start = () => paneWidth,
            Drag = (start, dx) =>
            {
                gridWidth = Math.Clamp(start + dx, paneMin, paneMax);
                UpdatePane();
            },
            End = DividerDone,
            DoubleClick = FitGridToColumns,
        };

        // ---- chart ----
        chartScroll = new ScrollViewer
        {
            Name = "chart-scroll",
            HorizontalScrollBarVisibility = ScrollBarVisibility.Visible,
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            AllowAutoHide = false,
            Content = chartBody,
        };
        DockPanel.SetDock(chartHeader, Dock.Top);
        var chart = new DockPanel { Children = { chartHeader, chartScroll } };

        Avalonia.Controls.Grid.SetColumn(gridHScroll, 0);
        Avalonia.Controls.Grid.SetColumn(divider, 1);
        Avalonia.Controls.Grid.SetColumn(chart, 2);
        mainArea.Children.AddRange([gridHScroll, divider, chart]);
        mainArea.SizeChanged += (_, _) => UpdatePane();

        // The grid and the chart scroll up and down together; the date header follows the chart sideways.
        gridScroll.ScrollChanged += (_, _) => SyncVertical(gridScroll, chartScroll);
        chartScroll.ScrollChanged += (_, _) =>
        {
            SyncVertical(chartScroll, gridScroll);
            chartHeader.OffsetX = chartScroll.Offset.X;
        };
        chartScroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty) SizeChartBody();
        };
        // The wheel: ⌘/Ctrl zooms around the pointer; over the header, or with Shift, it scrolls sideways.
        chartScroll.AddHandler(PointerWheelChangedEvent, (_, e) => OnChartWheel(e, header: false), RoutingStrategies.Tunnel);
        chartHeader.PointerWheelChanged += (_, e) => OnChartWheel(e, header: true);
        chartBody.PointerPressed += (_, e) =>
        {
            chartBody.Focus(); // so an edit in progress in the grid is committed
            projController.Select((int)Math.Floor(e.GetPosition(chartBody).Y / GanttLayout.ROW_HEIGHT));
        };

        var root = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        DockPanel.SetDock(summary, Dock.Top);
        var rule = new Border { Height = 1, Background = GanttColors.Brush(GanttColors.WeekLine) };
        DockPanel.SetDock(rule, Dock.Top);
        root.Children.AddRange([toolbar, summary, rule, mainArea]);
        Content = root;

        projController.Changed += (_, _) => Refresh();
        Refresh();
    }

    /// <summary>The window's current zoom, in pixels per day.</summary>
    public double DayWidth => dayWidth;

    public ProjectController Controller => projController;

    internal FileActions Files => files;

    private Panel AddTaskRow()
    {
        var add = new Button
        {
            Name = "add-task",
            Classes = { "tool" },
            Height = GanttLayout.ROW_HEIGHT,
            Margin = new Thickness(4, 0),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 4,
                Children =
                {
                    new MaterialIcon { Kind = MaterialIconKind.Plus, Width = 16, Height = 16 },
                    new TextBlock { Text = "Add task", FontSize = 13, VerticalAlignment = VerticalAlignment.Center },
                },
            },
        };
        add.Click += (_, _) => projController.AddTask(projController.Project.Tasks.Count == 0 ? null : projController.Project.Tasks.Count - 1);
        return new Panel { Height = GanttLayout.ROW_HEIGHT, Children = { add } };
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        notifications = new WindowNotificationManager(this) { Position = NotificationPosition.BottomRight, MaxItems = 3 };
        if (startupNotice is { } notice) Dispatcher.UIThread.Post(() => Notify(notice, TimeSpan.FromSeconds(8)), DispatcherPriority.Background);
    }

    /// <summary>A short message at the bottom of the window.</summary>
    private void Notify(string message) => Notify(message, TimeSpan.FromSeconds(4));

    private void Notify(string message, TimeSpan duration) =>
        notifications?.Show(new Notification(null, message, NotificationType.Information, duration));

    /// <summary>Runs an async action from a click or a key, reporting anything unexpected instead of losing it.</summary>
    private async void Run(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception e)
        {
            await DialogWindow.Error(this, "Something went wrong", e.Message);
        }
    }

    // ---- refresh -------------------------------------------------------------

    private void Refresh()
    {
        layout = new GanttLayout(projController.Schedule, dayWidth);
        RefreshToolbar();
        RefreshSummary();
        RefreshRows();
        RefreshChart();
    }

    private void RefreshToolbar()
    {
        var sel = projController.Selected;
        undoButton.IsEnabled = projController.CanUndo;
        redoButton.IsEnabled = projController.CanRedo;
        indentButton.IsEnabled = sel is { } i && projController.CanIndent(i);
        outdentButton.IsEnabled = sel is { } o && projController.CanOutdent(o);
        moveUpButton.IsEnabled = moveDownButton.IsEnabled = deleteButton.IsEnabled = sel is not null;
        zoomLabel.Content = $"{Math.Round(dayWidth / GanttLayout.DEFAULT_DAY_WIDTH * 100)}%";
        // Hover for the full path (the last project reopens on start-up).
        var file = projController.FilePath is { } path ? Path.GetFileName(path) : null;
        fileLabel.Text = $"{file ?? "Not saved yet"}{(projController.IsDirty ? " — edited" : "")}";
        ToolTip.SetTip(fileLabel, projController.FilePath ?? "Not saved to a file yet");
        Title = file is null ? "Ganttly" : $"{file}{(projController.IsDirty ? " •" : "")} — Ganttly";
    }

    private void RefreshSummary()
    {
        var s = projController.Schedule;
        var p = s.Project;
        var problems = s.Dates.Values.Count(d => d.Problem is not null);
        var late = s.IsLate;
        var children = summary.Children;
        children.Clear();
        TextBlock Text(string text, Color? color = null, bool bold = false, double size = 14, double left = 0) => new()
        {
            Text = text,
            FontSize = size,
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
            Foreground = GanttColors.Brush(color ?? GanttColors.Text),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(left, 0, 0, 0),
        };
        MaterialIcon Icon(MaterialIconKind kind, Color color) =>
            new() { Kind = kind, Width = 18, Height = 18, Foreground = GanttColors.Brush(color), Margin = new Thickness(24, 0, 4, 0) };

        children.Add(Text(p.Name, bold: true, size: 16));
        children.Add(Text($"{DayText.Format(s.Start)} – {DayText.Format(s.Finish)}", left: 24));
        children.Add(Text($"· {s.Calendar.WorkdaysBetween(s.Start, s.Finish)} working days", GanttColors.Muted, left: 8));
        if (p.Deadline is { } deadline)
        {
            var lateBy = late ? s.Calendar.WorkdaysBetween(deadline, s.Finish) - 1 : 0;
            children.Add(Icon(late ? MaterialIconKind.AlertOutline : MaterialIconKind.FlagOutline, late ? GanttColors.Deadline : GanttColors.Muted));
            children.Add(late
                ? Text($"Deadline {DayText.Format(deadline)}: late by {lateBy} working day{(lateBy == 1 ? "" : "s")}", GanttColors.Deadline, bold: true)
                : Text($"Deadline {DayText.Format(deadline)}: on track"));
        }
        if (problems > 0)
        {
            children.Add(Icon(MaterialIconKind.AlertCircleOutline, GanttColors.Problem));
            children.Add(Text($"{problems} task{(problems == 1 ? "" : "s")} with link problems", GanttColors.Problem));
        }
    }

    /// <summary>Updates the grid's rows in place: a task keeps its row (and a cell being edited keeps its focus).</summary>
    private void RefreshRows()
    {
        var tasks = projController.Project.Tasks;
        var existing = rows.ToDictionary(r => r.TaskId);
        var next = new List<TaskGridRow>(tasks.Count);
        for (var i = 0; i < tasks.Count; i++)
        {
            if (!existing.Remove(tasks[i].Id, out var row)) row = new TaskGridRow(projController, tasks[i].Id);
            row.Refresh(i, columns);
            next.Add(row);
        }
        if (!next.SequenceEqual(rows))
        {
            rowsPanel.Children.Clear();
            rowsPanel.Children.AddRange(next);
            rows.Clear();
            rows.AddRange(next);
        }
    }

    private void RefreshChart()
    {
        chartHeader.Layout = layout;
        chartBody.Layout = layout;
        chartBody.Selected = projController.Selected;
        chartBody.Width = layout.Width;
        SizeChartBody();
    }

    /// <summary>At least as tall as the window, so the shading reaches the bottom.</summary>
    private void SizeChartBody() =>
        chartBody.Height = Math.Max(layout.RowsHeight + BOTTOM_ROOM, chartScroll.Viewport.Height);

    private void SyncVertical(ScrollViewer from, ScrollViewer to)
    {
        if (syncing) return;
        syncing = true;
        var max = Math.Max(0, to.Extent.Height - to.Viewport.Height);
        to.Offset = to.Offset.WithY(Math.Min(from.Offset.Y, max));
        syncing = false;
    }

    // ---- grid width ----------------------------------------------------------

    /// <summary>
    /// The chart keeps at least <see cref="MIN_CHART_WIDTH"/>. The grid gets the
    /// rest, up to its columns' width; columns wider than the grid scroll sideways.
    /// </summary>
    private void UpdatePane()
    {
        var total = mainArea.Bounds.Width;
        var cols = columns.Width;
        gridContent.Width = cols;
        if (total <= 0) return;
        var room = total - DIVIDER_WIDTH - MIN_CHART_WIDTH;
        paneMin = cols < MIN_GRID_WIDTH ? cols : MIN_GRID_WIDTH;
        paneMax = room < paneMin ? paneMin : Math.Min(room, cols);
        paneWidth = Math.Clamp(gridWidth ?? cols, paneMin, paneMax);
        mainArea.ColumnDefinitions[0].Width = new GridLength(paneWidth);
        gridHeader.MaxGrowth = room - cols;
    }

    private void ResizeColumn(GridColumn col, double width)
    {
        columns = columns.Resized(col, width);
        gridHeader.Columns = columns;
        for (var i = 0; i < rows.Count; i++) rows[i].Refresh(i, columns);
        UpdatePane();
    }

    private void SaveGrid() => settings?.RememberGrid(columns.ToJson(), gridWidth);

    /// <summary>A divider dragged out to the columns' full width follows the columns again.</summary>
    private void DividerDone()
    {
        if (gridWidth is { } w && w >= columns.Width - 0.5)
        {
            gridWidth = null;
            UpdatePane();
        }
        SaveGrid();
    }

    private void FitGridToColumns()
    {
        gridWidth = null;
        UpdatePane();
        SaveGrid();
    }

    // ---- zoom and scrolling --------------------------------------------------

    private void Zoom(double by, double? anchorX = null) => SetDayWidth(dayWidth * by, anchorX);

    /// <summary>
    /// Changes the zoom, keeping the day at <paramref name="anchorX"/> (from the
    /// chart's left edge; default the middle) where it is on screen.
    /// </summary>
    private void SetDayWidth(double width, double? anchorX = null)
    {
        var next = Math.Clamp(width, MIN_DAY_WIDTH, MAX_DAY_WIDTH);
        if (next.Equals(dayWidth)) return;
        var anchor = anchorX ?? chartScroll.Viewport.Width / 2;
        var contentX = chartScroll.Offset.X + anchor;
        var ratio = next / dayWidth;
        dayWidth = next;
        layout = new GanttLayout(projController.Schedule, dayWidth);
        RefreshToolbar();
        RefreshChart();
        UpdateLayout();
        SetChartX(contentX * ratio - anchor);
    }

    /// <summary>Zooms so the whole plan fits the chart's width.</summary>
    private void Fit()
    {
        var fit = Math.Clamp(chartScroll.Viewport.Width / layout.Days, MIN_DAY_WIDTH, MAX_DAY_WIDTH);
        dayWidth = fit;
        layout = new GanttLayout(projController.Schedule, dayWidth);
        RefreshToolbar();
        RefreshChart();
        UpdateLayout();
        SetChartX(0);
    }

    private void ScrollToToday() => SetChartX(layout.XOf(layout.Today) - 120);

    private void SetChartX(double x)
    {
        var max = Math.Max(0, chartScroll.Extent.Width - chartScroll.Viewport.Width);
        chartScroll.Offset = chartScroll.Offset.WithX(Math.Clamp(x, 0, max));
    }

    private void OnChartWheel(PointerWheelEventArgs e, bool header)
    {
        if (e.KeyModifiers.HasFlag(CommandKey))
        {
            e.Handled = true;
            if (e.Delta.Y == 0) return;
            Zoom(e.Delta.Y > 0 ? 1.15 : 1 / 1.15, e.GetPosition(chartScroll).X);
            return;
        }
        if (header || e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            var by = e.Delta.X != 0 ? e.Delta.X : e.Delta.Y;
            if (by == 0) return;
            e.Handled = true;
            SetChartX(chartScroll.Offset.X - by * 50);
        }
    }

    // ---- keys and closing ----------------------------------------------------

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || !e.KeyModifiers.HasFlag(CommandKey)) return;
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        Action? WithSelection(Action<int> a) => () =>
        {
            if (projController.Selected is { } i) a(i);
        };
        Action? action = (e.Key, shift) switch
        {
            (Key.N, false) => () => Run(files.NewProject),
            (Key.O, false) => () => Run(files.Open),
            (Key.S, false) => () => Run(files.Save),
            (Key.S, true) => () => Run(files.SaveAs),
            (Key.E, false) => () => Run(() => files.ExportPng(dayWidth)),
            (Key.Z, false) => projController.Undo,
            (Key.Z, true) or (Key.Y, false) => projController.Redo,
            (Key.Enter, false) => () => projController.AddTask(projController.Selected),
            (Key.OemCloseBrackets, false) => WithSelection(projController.Indent),
            (Key.OemOpenBrackets, false) => WithSelection(projController.Outdent),
            (Key.Up, true) => WithSelection(projController.MoveUp),
            (Key.Down, true) => WithSelection(projController.MoveDown),
            (Key.Back or Key.Delete, false) => WithSelection(projController.DeleteTask),
            (Key.OemPlus or Key.Add, _) => () => Zoom(1.25),
            (Key.OemMinus or Key.Subtract, false) => () => Zoom(0.8),
            (Key.D0 or Key.NumPad0, false) => () => SetDayWidth(GanttLayout.DEFAULT_DAY_WIDTH),
            _ => null,
        };
        if (action is null) return;
        e.Handled = true;
        // Apply an edit in progress first, so it is saved, undone or exported with the rest.
        if (FocusManager?.GetFocusedElement() is EditCell cell) cell.Commit();
        action();
    }

    /// <summary>Asks before closing with unsaved changes.</summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (FocusManager?.GetFocusedElement() is EditCell cell) cell.Commit();
        if (closeConfirmed || !projController.IsDirty || e.Cancel) return;
        e.Cancel = true;
        Run(async () =>
        {
            if (!await files.OkToDiscard()) return;
            closeConfirmed = true;
            Close();
        });
    }
}
