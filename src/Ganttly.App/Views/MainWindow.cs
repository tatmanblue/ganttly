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
    private const double MinChartWidth = 200, MinGridWidth = 120, DividerWidth = 5;
    private const double MinDayWidth = 4, MaxDayWidth = 64;
    private const double BottomRoom = GanttLayout.RowHeight * 4;

    private static readonly bool Mac = OperatingSystem.IsMacOS();
    private static readonly string Mod = Mac ? "⌘" : "Ctrl+";
    private static readonly KeyModifiers CommandKey = Mac ? KeyModifiers.Meta : KeyModifiers.Control;

    private readonly ProjectController _c;
    private readonly AppSettings? _settings;
    private readonly string? _startupNotice;
    private readonly FileActions _files;

    // The grid's column widths, and the grid's width set with the divider
    // (null: as wide as its columns). Both are kept in the settings.
    private GridColumns _columns;
    private double? _gridWidth;
    // The grid's width and its limits in the last layout, for the divider drag.
    private double _paneWidth, _paneMin, _paneMax;

    /// <summary>Zoom: pixels per day. 100% is <see cref="GanttLayout.DefaultDayWidth"/>.</summary>
    private double _dayWidth = GanttLayout.DefaultDayWidth;

    private GanttLayout _layout;
    private bool _syncing, _closeConfirmed;
    private WindowNotificationManager? _notifications;

    // Toolbar.
    private readonly Button _undo, _redo, _indent, _outdent, _moveUp, _moveDown, _delete;
    private readonly Button _zoomLabel;
    private readonly TextBlock _fileLabel = new() { FontSize = 12, Foreground = GanttColors.Brush(GanttColors.Muted), VerticalAlignment = VerticalAlignment.Center, Name = "file-label" };
    private readonly StackPanel _summary = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 10), Spacing = 0, Name = "summary" };

    // Grid, divider and chart.
    private readonly Avalonia.Controls.Grid _mainArea = new() { ColumnDefinitions = new ColumnDefinitions($"Auto,{DividerWidth},*") };
    private readonly ScrollViewer _gridHScroll;
    private readonly DockPanel _gridContent = new();
    private readonly TaskGridHeader _gridHeader;
    private readonly ScrollViewer _gridScroll;
    private readonly StackPanel _rowsPanel = new();
    private readonly List<TaskGridRow> _rows = [];
    private readonly GanttHeaderView _chartHeader = new() { Name = "chart-header" };
    private readonly ScrollViewer _chartScroll;
    private readonly GanttBodyView _chartBody = new() { Name = "chart-body", HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Focusable = true, FocusAdorner = null };

    public MainWindow(ProjectController controller, AppSettings? settings = null, string? startupNotice = null)
    {
        _c = controller;
        _settings = settings;
        _startupNotice = startupNotice;
        _files = new FileActions(this, controller, settings, Notify);
        _columns = GridColumns.FromJson(settings?.GridColumns);
        _gridWidth = settings?.GridWidth;
        _layout = new GanttLayout(controller.Schedule, _dayWidth);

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
        int Sel() => _c.Selected ?? -1;

        _undo = Tool("undo", MaterialIconKind.Undo, $"Undo ({Mod}Z)", _c.Undo);
        _redo = Tool("redo", MaterialIconKind.Redo, $"Redo ({Mod}⇧Z)", _c.Redo);
        _indent = Tool("indent", MaterialIconKind.FormatIndentIncrease, $"Indent ({Mod}])", () => _c.Indent(Sel()));
        _outdent = Tool("outdent", MaterialIconKind.FormatIndentDecrease, $"Outdent ({Mod}[)", () => _c.Outdent(Sel()));
        _moveUp = Tool("move-up", MaterialIconKind.ArrowUp, $"Move up ({Mod}⇧↑)", () => _c.MoveUp(Sel()));
        _moveDown = Tool("move-down", MaterialIconKind.ArrowDown, $"Move down ({Mod}⇧↓)", () => _c.MoveDown(Sel()));
        _delete = Tool("delete", MaterialIconKind.DeleteOutline, $"Delete task ({Mod}⌫)", () => _c.DeleteTask(Sel()));
        _zoomLabel = new Button { Name = "zoom-label", Classes = { "tool" }, MinWidth = 52, Content = "100%", HorizontalContentAlignment = HorizontalAlignment.Center };
        ToolTip.SetTip(_zoomLabel, $"Zoom. Click for 100% ({Mod}0).");
        _zoomLabel.Click += (_, _) => SetDayWidth(GanttLayout.DefaultDayWidth);

        var tools = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            Children =
            {
                Tool("new", MaterialIconKind.FileDocumentPlusOutline, $"New project ({Mod}N)", () => Run(_files.NewProject)),
                Tool("open", MaterialIconKind.FolderOpenOutline, $"Open ({Mod}O)", () => Run(_files.Open)),
                Tool("save", MaterialIconKind.ContentSaveOutline, $"Save ({Mod}S)", () => Run(_files.Save)),
                Tool("save-as", MaterialIconKind.ContentSaveEditOutline, $"Save as ({Mod}⇧S)", () => Run(_files.SaveAs)),
                Tool("export", MaterialIconKind.ImageOutline, $"Export chart as PNG ({Mod}E)", () => Run(() => _files.ExportPng(_dayWidth))),
                Gap(),
                _undo,
                _redo,
                Gap(),
                Tool("add", MaterialIconKind.Plus, $"Add task below ({Mod}Enter)", () => _c.AddTask(_c.Selected)),
                _indent,
                _outdent,
                _moveUp,
                _moveDown,
                _delete,
                Gap(),
                Tool("zoom-out", MaterialIconKind.MagnifyMinusOutline, $"Zoom out ({Mod}- or {Mod}scroll)", () => Zoom(0.8)),
                _zoomLabel,
                Tool("zoom-in", MaterialIconKind.MagnifyPlusOutline, $"Zoom in ({Mod}= or {Mod}scroll)", () => Zoom(1.25)),
                Tool("fit", MaterialIconKind.FitToScreenOutline, "Fit the whole plan in the window", Fit),
                Tool("today", MaterialIconKind.CalendarToday, "Scroll to today", ScrollToToday),
                Gap(),
                Tool("settings", MaterialIconKind.Tune, "Project settings", () => Run(() => new ProjectSettingsDialog(_c).ShowDialog(this))),
            },
        };
        DockPanel.SetDock(_fileLabel, Dock.Right);
        _fileLabel.Margin = new Thickness(8, 0);
        var toolbar = new Border
        {
            Background = GanttColors.Brush(Color.FromUInt32(0xFFF4F4F8)),
            Padding = new Thickness(8, 4),
            Child = new DockPanel { Children = { _fileLabel, tools } },
        };

        // ---- grid ----
        _gridHeader = new TaskGridHeader(ResizeColumn, SaveGrid) { Columns = _columns };
        _gridScroll = new ScrollViewer
        {
            Name = "grid-scroll",
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            Content = new StackPanel
            {
                Children =
                {
                    _rowsPanel,
                    AddTaskRow(),
                    new Control { Height = GanttLayout.RowHeight * 3 },
                },
            },
        };
        DockPanel.SetDock(_gridHeader, Dock.Top);
        _gridContent.Children.Add(_gridHeader);
        _gridContent.Children.Add(_gridScroll);
        _gridContent.HorizontalAlignment = HorizontalAlignment.Left;
        _gridHScroll = new ScrollViewer
        {
            Name = "grid-hscroll",
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            AllowAutoHide = false,
            Content = _gridContent,
        };

        // Drag to give the grid or the chart more room; double-click to fit the columns.
        var divider = new ResizeHandle
        {
            Name = "grid-divider",
            Start = () => _paneWidth,
            Drag = (start, dx) =>
            {
                _gridWidth = Math.Clamp(start + dx, _paneMin, _paneMax);
                UpdatePane();
            },
            End = DividerDone,
            DoubleClick = FitGridToColumns,
        };

        // ---- chart ----
        _chartScroll = new ScrollViewer
        {
            Name = "chart-scroll",
            HorizontalScrollBarVisibility = ScrollBarVisibility.Visible,
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            AllowAutoHide = false,
            Content = _chartBody,
        };
        DockPanel.SetDock(_chartHeader, Dock.Top);
        var chart = new DockPanel { Children = { _chartHeader, _chartScroll } };

        Avalonia.Controls.Grid.SetColumn(_gridHScroll, 0);
        Avalonia.Controls.Grid.SetColumn(divider, 1);
        Avalonia.Controls.Grid.SetColumn(chart, 2);
        _mainArea.Children.AddRange([_gridHScroll, divider, chart]);
        _mainArea.SizeChanged += (_, _) => UpdatePane();

        // The grid and the chart scroll up and down together; the date header follows the chart sideways.
        _gridScroll.ScrollChanged += (_, _) => SyncVertical(_gridScroll, _chartScroll);
        _chartScroll.ScrollChanged += (_, _) =>
        {
            SyncVertical(_chartScroll, _gridScroll);
            _chartHeader.OffsetX = _chartScroll.Offset.X;
        };
        _chartScroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty) SizeChartBody();
        };
        // The wheel: ⌘/Ctrl zooms around the pointer; over the header, or with Shift, it scrolls sideways.
        _chartScroll.AddHandler(PointerWheelChangedEvent, (_, e) => OnChartWheel(e, header: false), RoutingStrategies.Tunnel);
        _chartHeader.PointerWheelChanged += (_, e) => OnChartWheel(e, header: true);
        _chartBody.PointerPressed += (_, e) =>
        {
            _chartBody.Focus(); // so an edit in progress in the grid is committed
            _c.Select((int)Math.Floor(e.GetPosition(_chartBody).Y / GanttLayout.RowHeight));
        };

        var root = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        DockPanel.SetDock(_summary, Dock.Top);
        var rule = new Border { Height = 1, Background = GanttColors.Brush(GanttColors.WeekLine) };
        DockPanel.SetDock(rule, Dock.Top);
        root.Children.AddRange([toolbar, _summary, rule, _mainArea]);
        Content = root;

        _c.Changed += (_, _) => Refresh();
        Refresh();
    }

    /// <summary>The window's current zoom, in pixels per day.</summary>
    public double DayWidth => _dayWidth;

    public ProjectController Controller => _c;

    internal FileActions Files => _files;

    private Panel AddTaskRow()
    {
        var add = new Button
        {
            Name = "add-task",
            Classes = { "tool" },
            Height = GanttLayout.RowHeight,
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
        add.Click += (_, _) => _c.AddTask(_c.Project.Tasks.Count == 0 ? null : _c.Project.Tasks.Count - 1);
        return new Panel { Height = GanttLayout.RowHeight, Children = { add } };
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        _notifications = new WindowNotificationManager(this) { Position = NotificationPosition.BottomRight, MaxItems = 3 };
        if (_startupNotice is { } notice) Dispatcher.UIThread.Post(() => Notify(notice, TimeSpan.FromSeconds(8)), DispatcherPriority.Background);
    }

    /// <summary>A short message at the bottom of the window.</summary>
    private void Notify(string message) => Notify(message, TimeSpan.FromSeconds(4));

    private void Notify(string message, TimeSpan duration) =>
        _notifications?.Show(new Notification(null, message, NotificationType.Information, duration));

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
        _layout = new GanttLayout(_c.Schedule, _dayWidth);
        RefreshToolbar();
        RefreshSummary();
        RefreshRows();
        RefreshChart();
    }

    private void RefreshToolbar()
    {
        var sel = _c.Selected;
        _undo.IsEnabled = _c.CanUndo;
        _redo.IsEnabled = _c.CanRedo;
        _indent.IsEnabled = sel is { } i && _c.CanIndent(i);
        _outdent.IsEnabled = sel is { } o && _c.CanOutdent(o);
        _moveUp.IsEnabled = _moveDown.IsEnabled = _delete.IsEnabled = sel is not null;
        _zoomLabel.Content = $"{Math.Round(_dayWidth / GanttLayout.DefaultDayWidth * 100)}%";
        // Hover for the full path (the last project reopens on start-up).
        var file = _c.FilePath is { } path ? Path.GetFileName(path) : null;
        _fileLabel.Text = $"{file ?? "Not saved yet"}{(_c.IsDirty ? " — edited" : "")}";
        ToolTip.SetTip(_fileLabel, _c.FilePath ?? "Not saved to a file yet");
        Title = file is null ? "Ganttly" : $"{file}{(_c.IsDirty ? " •" : "")} — Ganttly";
    }

    private void RefreshSummary()
    {
        var s = _c.Schedule;
        var p = s.Project;
        var problems = s.Dates.Values.Count(d => d.Problem is not null);
        var late = s.IsLate;
        var children = _summary.Children;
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
        var tasks = _c.Project.Tasks;
        var existing = _rows.ToDictionary(r => r.TaskId);
        var next = new List<TaskGridRow>(tasks.Count);
        for (var i = 0; i < tasks.Count; i++)
        {
            if (!existing.Remove(tasks[i].Id, out var row)) row = new TaskGridRow(_c, tasks[i].Id);
            row.Refresh(i, _columns);
            next.Add(row);
        }
        if (!next.SequenceEqual(_rows))
        {
            _rowsPanel.Children.Clear();
            _rowsPanel.Children.AddRange(next);
            _rows.Clear();
            _rows.AddRange(next);
        }
    }

    private void RefreshChart()
    {
        _chartHeader.Layout = _layout;
        _chartBody.Layout = _layout;
        _chartBody.Selected = _c.Selected;
        _chartBody.Width = _layout.Width;
        SizeChartBody();
    }

    /// <summary>At least as tall as the window, so the shading reaches the bottom.</summary>
    private void SizeChartBody() =>
        _chartBody.Height = Math.Max(_layout.RowsHeight + BottomRoom, _chartScroll.Viewport.Height);

    private void SyncVertical(ScrollViewer from, ScrollViewer to)
    {
        if (_syncing) return;
        _syncing = true;
        var max = Math.Max(0, to.Extent.Height - to.Viewport.Height);
        to.Offset = to.Offset.WithY(Math.Min(from.Offset.Y, max));
        _syncing = false;
    }

    // ---- grid width ----------------------------------------------------------

    /// <summary>
    /// The chart keeps at least <see cref="MinChartWidth"/>. The grid gets the
    /// rest, up to its columns' width; columns wider than the grid scroll sideways.
    /// </summary>
    private void UpdatePane()
    {
        var total = _mainArea.Bounds.Width;
        var cols = _columns.Width;
        _gridContent.Width = cols;
        if (total <= 0) return;
        var room = total - DividerWidth - MinChartWidth;
        _paneMin = cols < MinGridWidth ? cols : MinGridWidth;
        _paneMax = room < _paneMin ? _paneMin : Math.Min(room, cols);
        _paneWidth = Math.Clamp(_gridWidth ?? cols, _paneMin, _paneMax);
        _mainArea.ColumnDefinitions[0].Width = new GridLength(_paneWidth);
        _gridHeader.MaxGrowth = room - cols;
    }

    private void ResizeColumn(GridColumn col, double width)
    {
        _columns = _columns.Resized(col, width);
        _gridHeader.Columns = _columns;
        for (var i = 0; i < _rows.Count; i++) _rows[i].Refresh(i, _columns);
        UpdatePane();
    }

    private void SaveGrid() => _settings?.RememberGrid(_columns.ToJson(), _gridWidth);

    /// <summary>A divider dragged out to the columns' full width follows the columns again.</summary>
    private void DividerDone()
    {
        if (_gridWidth is { } w && w >= _columns.Width - 0.5)
        {
            _gridWidth = null;
            UpdatePane();
        }
        SaveGrid();
    }

    private void FitGridToColumns()
    {
        _gridWidth = null;
        UpdatePane();
        SaveGrid();
    }

    // ---- zoom and scrolling --------------------------------------------------

    private void Zoom(double by, double? anchorX = null) => SetDayWidth(_dayWidth * by, anchorX);

    /// <summary>
    /// Changes the zoom, keeping the day at <paramref name="anchorX"/> (from the
    /// chart's left edge; default the middle) where it is on screen.
    /// </summary>
    private void SetDayWidth(double width, double? anchorX = null)
    {
        var next = Math.Clamp(width, MinDayWidth, MaxDayWidth);
        if (next.Equals(_dayWidth)) return;
        var anchor = anchorX ?? _chartScroll.Viewport.Width / 2;
        var contentX = _chartScroll.Offset.X + anchor;
        var ratio = next / _dayWidth;
        _dayWidth = next;
        _layout = new GanttLayout(_c.Schedule, _dayWidth);
        RefreshToolbar();
        RefreshChart();
        UpdateLayout();
        SetChartX(contentX * ratio - anchor);
    }

    /// <summary>Zooms so the whole plan fits the chart's width.</summary>
    private void Fit()
    {
        var fit = Math.Clamp(_chartScroll.Viewport.Width / _layout.Days, MinDayWidth, MaxDayWidth);
        _dayWidth = fit;
        _layout = new GanttLayout(_c.Schedule, _dayWidth);
        RefreshToolbar();
        RefreshChart();
        UpdateLayout();
        SetChartX(0);
    }

    private void ScrollToToday() => SetChartX(_layout.X(_layout.Today) - 120);

    private void SetChartX(double x)
    {
        var max = Math.Max(0, _chartScroll.Extent.Width - _chartScroll.Viewport.Width);
        _chartScroll.Offset = _chartScroll.Offset.WithX(Math.Clamp(x, 0, max));
    }

    private void OnChartWheel(PointerWheelEventArgs e, bool header)
    {
        if (e.KeyModifiers.HasFlag(CommandKey))
        {
            e.Handled = true;
            if (e.Delta.Y == 0) return;
            Zoom(e.Delta.Y > 0 ? 1.15 : 1 / 1.15, e.GetPosition(_chartScroll).X);
            return;
        }
        if (header || e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            var by = e.Delta.X != 0 ? e.Delta.X : e.Delta.Y;
            if (by == 0) return;
            e.Handled = true;
            SetChartX(_chartScroll.Offset.X - by * 50);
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
            if (_c.Selected is { } i) a(i);
        };
        Action? action = (e.Key, shift) switch
        {
            (Key.N, false) => () => Run(_files.NewProject),
            (Key.O, false) => () => Run(_files.Open),
            (Key.S, false) => () => Run(_files.Save),
            (Key.S, true) => () => Run(_files.SaveAs),
            (Key.E, false) => () => Run(() => _files.ExportPng(_dayWidth)),
            (Key.Z, false) => _c.Undo,
            (Key.Z, true) or (Key.Y, false) => _c.Redo,
            (Key.Enter, false) => () => _c.AddTask(_c.Selected),
            (Key.OemCloseBrackets, false) => WithSelection(_c.Indent),
            (Key.OemOpenBrackets, false) => WithSelection(_c.Outdent),
            (Key.Up, true) => WithSelection(_c.MoveUp),
            (Key.Down, true) => WithSelection(_c.MoveDown),
            (Key.Back or Key.Delete, false) => WithSelection(_c.DeleteTask),
            (Key.OemPlus or Key.Add, _) => () => Zoom(1.25),
            (Key.OemMinus or Key.Subtract, false) => () => Zoom(0.8),
            (Key.D0 or Key.NumPad0, false) => () => SetDayWidth(GanttLayout.DefaultDayWidth),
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
        if (_closeConfirmed || !_c.IsDirty || e.Cancel) return;
        e.Cancel = true;
        Run(async () =>
        {
            if (!await _files.OkToDiscard()) return;
            _closeConfirmed = true;
            Close();
        });
    }
}
