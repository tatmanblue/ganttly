using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Ganttly.App.Gantt;
using Ganttly.App.Grid;
using Ganttly.State;

namespace Ganttly.App.Tests;

public class AppTests
{
    private static int Row(ProjectController c, string name) => c.Project.Tasks.FindIndex(t => t.Name == name);

    [AvaloniaFact]
    public void Shows_the_project_its_rows_the_chart_and_the_deadline_status()
    {
        var w = TestApp.Open();
        Assert.True(w.ShowsText("Website relaunch"));
        var name = w.Find<EditCell>($"name-{w.Controller.Project.Tasks[Row(w.Controller, "CMS integration")].Id}");
        Assert.Equal("CMS integration", name.Text);
        Assert.True(w.ShowsTextContaining("late by 1 working day"));
        var body = w.Find<GanttBodyView>("chart-body");
        Assert.True(body.Bounds.Width > 1000);
        Assert.True(body.Bounds.Height >= body.Layout!.RowsHeight);
    }

    [AvaloniaFact]
    public void The_toolbar_file_name_shows_the_full_path_on_hover()
    {
        var w = TestApp.Open();
        var label = w.Find<TextBlock>("file-label");
        Assert.Equal("Not saved to a file yet", ToolTip.GetTip(label));
        var path = Path.Combine("plans", "website-relaunch.ganttly");
        w.Controller.Saved(path);
        w.Pump();
        Assert.Equal("website-relaunch.ganttly", label.Text);
        Assert.Equal(path, ToolTip.GetTip(label));
    }

    [AvaloniaFact]
    public void The_Status_column_pick_a_status_from_the_menu_summaries_show_their_tasks_status()
    {
        var w = TestApp.Open();
        var c = w.Controller;
        var row = Row(c, "Stakeholder interviews");
        var id = c.Project.Tasks[row].Id;
        var discovery = Row(c, "Discovery");
        Assert.False(w.Find<Button>($"status-{c.Project.Tasks[discovery].Id}").IsVisible); // a summary has no menu

        var button = w.Find<Button>($"status-{id}");
        void Pick(WorkStatus s)
        {
            var item = ((MenuFlyout)button.Flyout!).Items.OfType<MenuItem>().Single(m => m.Name == $"status-{id}-{s}");
            w.Click(button); // opens the menu and selects the row
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            button.Flyout!.Hide();
            w.Pump();
        }

        Pick(WorkStatus.Started);
        Assert.Equal(WorkStatus.Started, c.Project.Tasks[row].Status);
        Assert.Equal(row, c.Selected);
        Assert.Equal(WorkStatus.Started, c.Project.StatusAt(discovery));
        Assert.Equal(2, w.Texts().Count(t => t.Text == "Started")); // the task and its summary

        Pick(WorkStatus.Cancelled);
        Assert.True(w.RowFor(id).ShowsStrikethrough);

        c.Undo();
        w.Pump();
        Assert.Equal(WorkStatus.Started, c.Project.Tasks[row].Status);
        Assert.False(w.RowFor(id).ShowsStrikethrough);
    }

    [AvaloniaFact]
    public void Editing_a_duration_in_the_grid_moves_the_plan_and_the_deadline_status()
    {
        var w = TestApp.Open();
        var c = w.Controller;
        var row = Row(c, "Fix issues");
        var days = w.Find<EditCell>($"days-{c.Project.Tasks[row].Id}");
        days.Focus();
        days.Text = "1";
        w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        w.Pump();
        Assert.Equal(1, c.Project.Tasks[row].DurationDays);
        Assert.False(w.ShowsTextContaining("late by"));
        Assert.True(w.ShowsTextContaining("on track"));
    }

    [AvaloniaFact]
    public void A_bad_entry_is_refused_and_the_cell_goes_back()
    {
        var w = TestApp.Open();
        var c = w.Controller;
        var links = w.Find<EditCell>($"links-{c.Project.Tasks[3].Id}");
        var before = links.Text;
        links.Focus();
        links.Text = "two";
        w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        w.Pump();
        Assert.Equal(before, links.Text);
        Assert.Contains("bad", links.Classes);
        Assert.False(c.IsDirty);
    }

    [AvaloniaFact]
    public void Typing_a_start_date_pins_it_and_clearing_it_unpins()
    {
        var w = TestApp.Open();
        var c = w.Controller;
        var row = Row(c, "Audit the current site");
        var start = w.Find<EditCell>($"start-{c.Project.Tasks[row].Id}");
        start.Focus();
        start.Text = "11/16";
        w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        w.Pump();
        Assert.Equal(new DateOnly(2026, 11, 16), c.Project.Tasks[row].StartNoEarlierThan);
        Assert.Equal("Mon 11/16", start.Text);
        start.Text = "";
        w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        w.Pump();
        Assert.Null(c.Project.Tasks[row].StartNoEarlierThan);
    }

    [AvaloniaFact]
    public void Keyboard_shortcuts_add_indent_and_undo()
    {
        var w = TestApp.Open();
        var c = w.Controller;
        var count = c.Project.Tasks.Count;
        c.Select(0);
        var cmd = OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Control;
        w.KeyPress(Key.Enter, cmd, PhysicalKey.Enter, null);
        w.Pump();
        Assert.Equal(count + 1, c.Project.Tasks.Count);
        w.KeyPress(Key.Z, cmd, PhysicalKey.Z, "z");
        w.Pump();
        Assert.Equal(count, c.Project.Tasks.Count);
    }

    [AvaloniaFact]
    public void The_chart_scrolls_sideways_with_the_wheel_over_the_date_header_and_scrollbars_always_show()
    {
        var w = TestApp.Open();
        var scroll = w.Find<ScrollViewer>("chart-scroll");
        Assert.True(scroll.Extent.Width - scroll.Viewport.Width > 0); // the chart is wider than the window
        var header = w.Find<GanttHeaderView>("chart-header");
        w.MouseMove(header.Centre(w));
        w.MouseWheel(header.Centre(w), new Vector(0, -1));
        w.Pump();
        Assert.Equal(50, scroll.Offset.X);
        Assert.Equal(50, header.OffsetX); // the header follows
        Assert.Equal(ScrollBarVisibility.Visible, scroll.HorizontalScrollBarVisibility);
        Assert.Equal(ScrollBarVisibility.Visible, scroll.VerticalScrollBarVisibility);
        Assert.False(scroll.AllowAutoHide);
    }

    [AvaloniaFact]
    public void Zoom_the_buttons_change_and_show_the_zoom_Fit_makes_the_whole_plan_fit()
    {
        var w = TestApp.Open();
        var label = w.Find<Button>("zoom-label");
        Assert.Equal("100%", label.Content);
        w.Click(w.Find<Button>("zoom-in"));
        Assert.Equal("125%", label.Content);
        w.Click(w.Find<Button>("fit"));
        var scroll = w.Find<ScrollViewer>("chart-scroll");
        Assert.True(scroll.Extent.Width - scroll.Viewport.Width < 1);
        w.Click(label);
        Assert.Equal("100%", label.Content);
    }

    [AvaloniaFact]
    public void Ctrl_wheel_over_the_chart_zooms()
    {
        var w = TestApp.Open();
        var body = w.Find<GanttBodyView>("chart-body");
        var at = w.Find<ScrollViewer>("chart-scroll").Centre(w);
        w.MouseMove(at);
        w.MouseWheel(at, new Vector(0, 1), OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Control);
        w.Pump();
        Assert.Equal(GanttLayout.DEFAULT_DAY_WIDTH * 1.15, body.Layout!.DayWidth, 3);
    }

    [AvaloniaFact]
    public void Clicking_a_chart_row_selects_it()
    {
        var w = TestApp.Open();
        var body = w.Find<GanttBodyView>("chart-body");
        var at = body.TranslatePoint(new Point(40, GanttLayout.ROW_HEIGHT * 3.5), w)!.Value;
        w.MouseDown(at, MouseButton.Left);
        w.MouseUp(at, MouseButton.Left);
        w.Pump();
        Assert.Equal(3, w.Controller.Selected);
        Assert.Equal(3, body.Selected);
    }

    [AvaloniaFact]
    public void PNG_export_produces_a_PNG_of_the_whole_chart()
    {
        var layout = new GanttLayout(new ProjectController(SampleProject.Load()).Schedule, today: new DateOnly(2026, 10, 29));
        var bytes = PngExport.Render(layout, pixelRatio: 1);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, bytes[..8]);
        Assert.True(bytes.Length > 10000);
        using var bitmap = PngExport.RenderBitmap(layout, pixelRatio: 2);
        var size = PngExport.SizeOf(layout);
        Assert.Equal((int)Math.Ceiling(size.Width * 2), bitmap.PixelSize.Width);
    }

    [AvaloniaFact]
    public void Project_names_make_safe_file_names()
    {
        Assert.Equal("Website relaunch", PngExport.SafeName("Website relaunch"));
        Assert.Equal("Q3 plan v2", PngExport.SafeName("Q3: plan / v2?"));
        Assert.Equal("project", PngExport.SafeName("???"));
    }
}
