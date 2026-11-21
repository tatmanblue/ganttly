using Avalonia.Media;
using Avalonia.Media.Immutable;
using Ganttly.Model;

namespace Ganttly.App.Gantt;

/// <summary>Colours used by the chart, the grid and the PNG export.</summary>
public static class GanttColors
{
    public static readonly Color Weekend = Color.FromUInt32(0xFFF1F1F3);
    public static readonly Color GridLine = Color.FromUInt32(0xFFE4E4E8);
    public static readonly Color WeekLine = Color.FromUInt32(0xFFD2D2D8);
    public static readonly Color Text = Color.FromUInt32(0xFF1F2330);
    public static readonly Color Muted = Color.FromUInt32(0xFF6B7080);
    public static readonly Color Summary = Color.FromUInt32(0xFF3A3F55);
    public static readonly Color Selected = Color.FromUInt32(0x1A3D5AFE);
    public static readonly Color Today = Color.FromUInt32(0xFF9AA0AE);
    public static readonly Color Deadline = Color.FromUInt32(0xFFD93025);
    public static readonly Color Problem = Color.FromUInt32(0xFFD93025);
    public static readonly Color Link = Color.FromUInt32(0xFF8A8FA0);
    public static readonly Color Accent = Color.FromUInt32(0xFF3D5AFE);

    /// <summary>Task status colours (the grid's Status column and the PNG's table).</summary>
    public static readonly Color Started = Color.FromUInt32(0xFF3D5AFE);
    public static readonly Color Done = Color.FromUInt32(0xFF2E7D32);

    /// <summary>One colour per top-level block, in order.</summary>
    public static readonly IReadOnlyList<Color> Palette =
    [
        Color.FromUInt32(0xFF4472C4),
        Color.FromUInt32(0xFFED7D31),
        Color.FromUInt32(0xFF70AD47),
        Color.FromUInt32(0xFF00A2C7),
        Color.FromUInt32(0xFFBF8F00),
        Color.FromUInt32(0xFF8E5BD0),
        Color.FromUInt32(0xFF5E7C8B),
        Color.FromUInt32(0xFFD45D79),
    ];

    public static Color ForStatus(WorkStatus s) => s switch
    {
        WorkStatus.Started => Started,
        WorkStatus.Done => Done,
        _ => Muted,
    };

    private static readonly Dictionary<Color, IImmutableSolidColorBrush> Brushes = [];

    /// <summary>A shared immutable brush for <paramref name="c"/>.</summary>
    public static IImmutableSolidColorBrush Brush(Color c)
    {
        lock (Brushes)
        {
            if (!Brushes.TryGetValue(c, out var b)) Brushes[c] = b = new ImmutableSolidColorBrush(c);
            return b;
        }
    }

    public static Color WithAlpha(this Color c, double alpha) => Color.FromArgb((byte)Math.Round(alpha * 255), c.R, c.G, c.B);
}
