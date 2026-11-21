using System.Collections.Immutable;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Ganttly.Model;

namespace Ganttly.IO;

/// <summary>
/// The <c>.ganttly</c> file: UTF-8 JSON (docs/file-format.md).
/// Only what the user entered is saved; dates are worked out again on load.
/// </summary>
public static partial class ProjectFile
{
    public const int FORMAT_VERSION = 1;
    public const string EXTENSION = "ganttly";

    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true,
        IndentSize = 2,
        // Names and notes stay readable in the file (é, –, emoji), as UTF-8.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Encode(Project p) => ToJson(p).ToJsonString(Indented);

    public static Project Decode(string text)
    {
        JsonNode? json;
        try
        {
            json = JsonNode.Parse(text);
        }
        catch (JsonException e)
        {
            throw new ProjectFileException($"Not a Ganttly project file ({e.Message}).");
        }
        if (json is not JsonObject obj) throw new ProjectFileException("Not a Ganttly project file.");
        return FromJson(obj);
    }

    public static JsonObject ToJson(Project p)
    {
        var json = new JsonObject
        {
            ["format"] = "ganttly",
            ["version"] = FORMAT_VERSION,
            ["name"] = p.Name,
            ["start"] = FormatDate(p.Start),
        };
        if (p.Deadline is { } deadline) json["deadline"] = FormatDate(deadline);
        json["holidays"] = new JsonArray([.. p.Holidays.Order().Select(h => (JsonNode)FormatDate(h))]);
        var tasks = new JsonArray();
        foreach (var t in p.Tasks)
        {
            var task = new JsonObject
            {
                ["id"] = t.Id,
                ["name"] = t.Name,
                ["duration"] = t.DurationDays,
            };
            if (t.OutlineLevel != 0) task["level"] = t.OutlineLevel;
            if (!t.Dependencies.IsEmpty)
            {
                task["dependsOn"] = new JsonArray([.. t.Dependencies.Select(d => d.LagDays == 0
                    ? (JsonNode)d.TaskId
                    : new JsonObject { ["id"] = d.TaskId, ["lag"] = d.LagDays })]);
            }
            if (t.StartNoEarlierThan is { } pinned) task["startNoEarlierThan"] = FormatDate(pinned);
            if (t.PercentComplete != 0) task["percentComplete"] = t.PercentComplete;
            if (t.Notes.Length != 0) task["notes"] = t.Notes;
            if (t.Status != WorkStatus.NotStarted) task["status"] = t.Status.ToJson();
            tasks.Add(task);
        }
        json["tasks"] = tasks;
        return json;
    }

    public static Project FromJson(JsonObject j)
    {
        if (Str(j["format"]) != "ganttly") throw new ProjectFileException("Not a Ganttly project file.");
        var versionNode = j["version"];
        int? version = versionNode is JsonValue v && v.TryGetValue<int>(out var n) ? n : null;
        if (version is null || version > FORMAT_VERSION)
        {
            throw new ProjectFileException($"This file needs a newer Ganttly (file version {versionNode?.ToJsonString() ?? "missing"}).");
        }
        try
        {
            var tasks = ImmutableList.CreateBuilder<ProjectTask>();
            foreach (var node in Array(j["tasks"]))
            {
                var t = node as JsonObject ?? throw new ProjectFileException("A task isn't an object.");
                tasks.Add(new ProjectTask
                {
                    Id = Int(t["id"]) ?? throw new ProjectFileException("A task has no id."),
                    Name = Str(t["name"]) ?? "",
                    DurationDays = Int(t["duration"]) ?? 1,
                    OutlineLevel = Int(t["level"]) ?? 0,
                    Dependencies = [.. Array(t["dependsOn"]).Select(ReadDependency)],
                    StartNoEarlierThan = t["startNoEarlierThan"] is null ? null : ParseDate(t["startNoEarlierThan"]),
                    PercentComplete = Int(t["percentComplete"]) ?? 0,
                    Notes = Str(t["notes"]) ?? "",
                    Status = WorkStatusText.FromJson(t["status"] is JsonValue sv && sv.TryGetValue<string>(out var s) ? s : null),
                });
            }
            if (tasks.Select(t => t.Id).Distinct().Count() != tasks.Count) throw new ProjectFileException("Two tasks share an id.");
            return new Project
            {
                Name = Str(j["name"]) ?? "Untitled project",
                Start = ParseDate(j["start"]),
                Deadline = j["deadline"] is null ? null : ParseDate(j["deadline"]),
                Holidays = [.. Array(j["holidays"]).Select(ParseDate)],
                Tasks = tasks.ToImmutable(),
            };
        }
        catch (ProjectFileException)
        {
            throw;
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException or ArgumentException)
        {
            throw new ProjectFileException($"The project file is damaged ({e.Message}).");
        }
    }

    private static Dependency ReadDependency(JsonNode? d) => d switch
    {
        JsonObject o => new Dependency(Int(o["id"]) ?? throw new ProjectFileException("A link has no id."), Int(o["lag"]) ?? 0),
        _ => new Dependency(Int(d) ?? throw new ProjectFileException("A link has no id.")),
    };

    private static JsonArray Array(JsonNode? n) => n switch
    {
        null => [],
        JsonArray a => a,
        _ => throw new ProjectFileException("The project file is damaged (expected a list)."),
    };

    /// <summary>An integer, null when missing; a value of the wrong type throws (damaged file).</summary>
    private static int? Int(JsonNode? n) => n?.GetValue<int>();

    private static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    public static string FormatDate(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateOnly ParseDate(JsonNode? n)
    {
        var s = Str(n);
        if (s is null || !IsoDate().IsMatch(s) ||
            !DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
        {
            throw new ProjectFileException($"Bad date \"{s ?? n?.ToJsonString()}\" (expected YYYY-MM-DD).");
        }
        return d;
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}$")]
    private static partial Regex IsoDate();
}

/// <summary>A file that can't be read as a project, with a message for the user.</summary>
public sealed class ProjectFileException(string message) : Exception(message);
