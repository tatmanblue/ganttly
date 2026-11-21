using System.Text.Json;
using System.Text.Json.Nodes;

namespace Ganttly.IO;

/// <summary>
/// Small per-user settings kept between launches (<c>settings.json</c>): the last
/// project opened or saved, so the app reopens it, and the task grid's column
/// widths and width.
/// <para>Stored in the usual place for each system:</para>
/// <list type="bullet">
/// <item>macOS: ~/Library/Application Support/Ganttly</item>
/// <item>Windows: %APPDATA%\Ganttly</item>
/// <item>Linux: $XDG_CONFIG_HOME/ganttly (or ~/.config/ganttly)</item>
/// </list>
/// Every method that writes never throws: losing a setting must not stop an
/// open or a save.
/// </summary>
public sealed class AppSettings
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public AppSettings(string directory)
    {
        Directory = directory;
    }

    /// <summary>Where the settings file lives. Tests pass a temporary folder.</summary>
    public string Directory { get; }

    private string FilePath => Path.Combine(Directory, "settings.json");

    /// <summary>The settings folder for this user and system, or null if it can't be worked out.</summary>
    public static AppSettings? ForThisMachine()
    {
        string? dir = null;
        var home = Environment.GetEnvironmentVariable("HOME");
        if (OperatingSystem.IsMacOS())
        {
            if (home is not null) dir = Path.Combine(home, "Library", "Application Support", "Ganttly");
        }
        else if (OperatingSystem.IsWindows())
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (appData.Length > 0) dir = Path.Combine(appData, "Ganttly");
        }
        else
        {
            var config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } xdg
                ? xdg
                : home is null ? null : Path.Combine(home, ".config");
            if (config is not null) dir = Path.Combine(config, "ganttly");
        }
        return dir is null ? null : new AppSettings(dir);
    }

    private JsonObject Read()
    {
        try
        {
            return JsonNode.Parse(File.ReadAllText(FilePath)) as JsonObject ?? [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return []; // No file yet, or unreadable: start fresh.
        }
    }

    private void Write(JsonObject settings)
    {
        System.IO.Directory.CreateDirectory(Directory);
        File.WriteAllText(FilePath, settings.ToJsonString(Indented));
    }

    private void TryUpdate(Action<JsonObject> change, bool createIfMissing = true)
    {
        try
        {
            if (!createIfMissing && !File.Exists(FilePath)) return;
            var s = Read();
            change(s);
            Write(s);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Ignore: the app still works, it just doesn't remember this next time.
        }
    }

    /// <summary>The project file to reopen on start-up, or null.</summary>
    public string? LastProjectPath =>
        Read()["lastProject"] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    /// <summary>Remembers <paramref name="path"/> as the project to reopen.</summary>
    public void RememberProject(string path) => TryUpdate(s => s["lastProject"] = path);

    public void ForgetProject() => TryUpdate(s => s.Remove("lastProject"), createIfMissing: false);

    /// <summary>The saved grid column widths by column name, or null if none were saved.</summary>
    public JsonObject? GridColumns => Grid?["columns"] as JsonObject;

    /// <summary>The saved width of the grid pane, or null: as wide as its columns.</summary>
    public double? GridWidth =>
        Grid?["width"] is JsonValue v && v.TryGetValue<double>(out var w) && double.IsFinite(w) && w > 0 ? w : null;

    private JsonObject? Grid => Read()["grid"] as JsonObject;

    /// <summary>
    /// Remembers the grid's column widths and its width (null: as wide as its
    /// columns), keeping the other settings.
    /// </summary>
    public void RememberGrid(IReadOnlyDictionary<string, double> columns, double? width = null) => TryUpdate(s =>
    {
        var grid = new JsonObject { ["columns"] = new JsonObject([.. columns.Select(c => KeyValuePair.Create(c.Key, (JsonNode?)c.Value))]) };
        if (width is { } w) grid["width"] = w;
        s["grid"] = grid;
    });
}
