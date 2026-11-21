using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Ganttly.App.Grid;
using Ganttly.App.Views;
using Ganttly.IO;

namespace Ganttly.App.Tests;

public sealed class GridResizeTests : IDisposable
{
    private readonly string _tmp = Directory.CreateTempSubdirectory("ganttly_grid_").FullName;
    private readonly AppSettings _settings;

    public GridResizeTests() => _settings = new AppSettings(Path.Combine(_tmp, "settings"));

    public void Dispose() => Directory.Delete(_tmp, recursive: true);

    private MainWindow Open(double width = 1600) => TestApp.Open(settings: _settings, width: width);

    private static double ColumnWidth(MainWindow w, GridColumn c) => w.Find<Panel>($"header-{GridColumns.Key(c)}").Bounds.Width;

    /// <summary>Where the chart starts: the right edge of the divider.</summary>
    private static double ChartLeft(MainWindow w) => w.Find<ResizeHandle>("grid-divider").Right(w);

    private static double GridHScrollMax(MainWindow w)
    {
        var s = w.Find<ScrollViewer>("grid-hscroll");
        return Math.Max(0, s.Extent.Width - s.Viewport.Width);
    }

    private double? SavedColumn(string name) => _settings.GridColumns?[name] is JsonValue v ? (double)v : null;

    [AvaloniaFact]
    public void Dragging_a_column_edge_resizes_it_and_moves_the_chart_double_click_resets_it()
    {
        var w = Open();
        var left = ChartLeft(w);
        w.Drag(w.Find<ResizeHandle>("resize-name"), 50);
        Assert.Equal(350, ColumnWidth(w, GridColumn.Name));
        Assert.Equal(left + 50, ChartLeft(w));
        Assert.Equal(350, SavedColumn("name"));

        // Anywhere on the title, not only the edge.
        w.DoubleClick(w.Find<Panel>("header-name"));
        Assert.Equal(300, ColumnWidth(w, GridColumn.Name));
        Assert.Equal(left, ChartLeft(w));
        Assert.Equal(300, SavedColumn("name"));
    }

    [AvaloniaFact]
    public void Columns_keep_a_minimum_width_the_chart_keeps_200_px_and_id_is_fixed()
    {
        var w = Open();
        w.Drag(w.Find<ResizeHandle>("resize-days"), -100);
        Assert.Equal(40, ColumnWidth(w, GridColumn.Days));

        w.Drag(w.Find<ResizeHandle>("resize-name"), 2000);
        Assert.Equal(1600 - 200, ChartLeft(w));

        Assert.Throws<InvalidOperationException>(() => w.Find<ResizeHandle>("resize-id"));
    }

    [AvaloniaFact]
    public void The_divider_narrows_the_grid_which_then_scrolls_sideways_double_click_fits_the_columns()
    {
        var w = Open();
        var full = ChartLeft(w);
        w.Drag(w.Find<ResizeHandle>("grid-divider"), -300);
        Assert.Equal(full - 300, ChartLeft(w));
        Assert.Equal(300, GridHScrollMax(w), 0);
        Assert.NotNull(_settings.GridWidth);

        // The grid never gets wider than its columns.
        w.Drag(w.Find<ResizeHandle>("grid-divider"), 900);
        Assert.Equal(full, ChartLeft(w));
        Assert.Null(_settings.GridWidth); // back to following the columns

        w.Drag(w.Find<ResizeHandle>("grid-divider"), -300);
        w.DoubleClick(w.Find<ResizeHandle>("grid-divider"));
        Assert.Equal(full, ChartLeft(w));
        Assert.Equal(0, GridHScrollMax(w), 0);
    }

    [AvaloniaFact]
    public void When_the_window_gets_narrower_the_chart_keeps_200_px_and_the_grid_scrolls()
    {
        var w = Open();
        w.Drag(w.Find<ResizeHandle>("resize-name"), 500);
        w.Width = 1500;
        w.Pump();
        Assert.Equal(1500 - 200, ChartLeft(w));
        Assert.Equal(GridColumns.Defaults.Width + 500 - (1500 - 200 - 5), GridHScrollMax(w), 0);
    }

    [AvaloniaFact]
    public void Saved_widths_come_back_on_the_next_start()
    {
        _settings.RememberGrid(new Dictionary<string, double> { ["name"] = 420, ["links"] = 90 }, 500);
        var w = Open();
        Assert.Equal(420, ColumnWidth(w, GridColumn.Name));
        Assert.Equal(90, ColumnWidth(w, GridColumn.Links));
        Assert.Equal(100, ColumnWidth(w, GridColumn.Start));
        Assert.Equal(500, w.Find<ScrollViewer>("grid-hscroll").Bounds.Width);
    }

    [AvaloniaFact]
    public void Saved_widths_that_make_no_sense_take_the_defaults()
    {
        var cols = GridColumns.FromJson(JsonNode.Parse("""{"name":"wide","days":-5,"start":10,"id":99}"""));
        Assert.Equal(300, cols[GridColumn.Name]);
        Assert.Equal(60, cols[GridColumn.Days]);
        Assert.Equal(70, cols[GridColumn.Start]); // raised to its minimum
        Assert.Equal(40, cols[GridColumn.Id]); // # is not resizable
        Assert.Equal(300, GridColumns.FromJson(JsonValue.Create("junk"))[GridColumn.Name]);
    }
}
