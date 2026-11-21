using System.Collections.Frozen;
using System.Text.Json.Nodes;

namespace Ganttly.App.Grid;

/// <summary>The task grid's columns.</summary>
public enum GridColumn
{
    Id,
    Name,
    Status,
    Days,
    Start,
    Finish,
    Links,
}

/// <summary>
/// Column widths of the task grid. All but <see cref="GridColumn.Id"/> can be
/// resized. Kept in <c>settings.json</c>, keyed by the column's name.
/// </summary>
public sealed class GridColumns
{
    private readonly FrozenDictionary<GridColumn, double> _widths;

    private GridColumns(IDictionary<GridColumn, double> widths) => _widths = widths.ToFrozenDictionary();

    /// <summary>The default widths.</summary>
    public static GridColumns Defaults { get; } = new(new Dictionary<GridColumn, double>
    {
        [GridColumn.Id] = 40,
        [GridColumn.Name] = 300,
        [GridColumn.Status] = 110,
        [GridColumn.Days] = 60,
        [GridColumn.Start] = 100,
        [GridColumn.Finish] = 100,
        [GridColumn.Links] = 110,
    });

    /// <summary>The narrowest each column can be made.</summary>
    public static IReadOnlyDictionary<GridColumn, double> Minimums { get; } = new Dictionary<GridColumn, double>
    {
        [GridColumn.Id] = 40,
        [GridColumn.Name] = 80,
        [GridColumn.Status] = 40,
        [GridColumn.Days] = 40,
        [GridColumn.Start] = 70,
        [GridColumn.Finish] = 70,
        [GridColumn.Links] = 50,
    }.ToFrozenDictionary();

    public double this[GridColumn c] => _widths[c];

    /// <summary>All the columns together.</summary>
    public double Width => _widths.Values.Sum();

    public static bool Resizable(GridColumn c) => c != GridColumn.Id;

    /// <summary>The name a column is saved under: id, name, status, days, start, finish, links.</summary>
    public static string Key(GridColumn c) => c.ToString().ToLowerInvariant();

    /// <summary><paramref name="c"/> at <paramref name="width"/> (whole pixels), kept to its minimum.</summary>
    public GridColumns Resized(GridColumn c, double width)
    {
        if (!Resizable(c)) return this;
        var w = width < Minimums[c] ? Minimums[c] : Math.Round(width);
        return new GridColumns(new Dictionary<GridColumn, double>(_widths) { [c] = w });
    }

    public Dictionary<string, double> ToJson() =>
        Enum.GetValues<GridColumn>().Where(Resizable).ToDictionary(Key, c => this[c]);

    /// <summary>Reads the widths saved in the settings. A missing or bad value takes its default.</summary>
    public static GridColumns FromJson(JsonNode? json)
    {
        var cols = Defaults;
        if (json is not JsonObject obj) return cols;
        foreach (var c in Enum.GetValues<GridColumn>().Where(Resizable))
        {
            if (obj[Key(c)] is JsonValue v && v.TryGetValue<double>(out var w) && double.IsFinite(w) && w > 0 && w < 5000)
            {
                cols = cols.Resized(c, w);
            }
        }
        return cols;
    }
}
