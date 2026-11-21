using System.Collections.Immutable;

namespace Ganttly.Model;

// The project data: what the user edits and what the file stores.
//
// Dates are calendar days with no time of day (DateOnly), so time zones never
// move a task. Everything here is immutable: an edit makes a new Project.

/// <summary>
/// A finish-to-start link: this task starts after <see cref="TaskId"/> finishes,
/// plus <see cref="LagDays"/> working days (negative lag overlaps the two).
/// </summary>
public readonly record struct Dependency(int TaskId, int LagDays = 0)
{
    /// <summary>"5", "5+3" or "5-2": the form the grid shows and reads.</summary>
    public override string ToString() => LagDays switch
    {
        0 => $"{TaskId}",
        > 0 => $"{TaskId}+{LagDays}",
        _ => $"{TaskId}{LagDays}",
    };
}

/// <summary>
/// Where a task stands. A summary's status is worked out from the tasks under
/// it (<see cref="Project.StatusAt"/>); its own is ignored.
/// </summary>
public enum WorkStatus
{
    NotStarted,
    Started,
    Done,
    Cancelled,
}

public static class WorkStatusText
{
    public static string Label(this WorkStatus s) => s switch
    {
        WorkStatus.Started => "Started",
        WorkStatus.Done => "Done",
        WorkStatus.Cancelled => "Cancelled",
        _ => "Not started",
    };

    /// <summary>The file's value: notStarted, started, done or cancelled.</summary>
    public static string ToJson(this WorkStatus s) => s switch
    {
        WorkStatus.Started => "started",
        WorkStatus.Done => "done",
        WorkStatus.Cancelled => "cancelled",
        _ => "notStarted",
    };

    /// <summary>Reads the file's value; anything else reads as <see cref="WorkStatus.NotStarted"/>.</summary>
    public static WorkStatus FromJson(string? v) => v switch
    {
        "started" => WorkStatus.Started,
        "done" => WorkStatus.Done,
        "cancelled" => WorkStatus.Cancelled,
        _ => WorkStatus.NotStarted,
    };
}

/// <summary>
/// One row of the plan. A task followed by rows with a deeper
/// <see cref="OutlineLevel"/> is a summary: its dates come from those rows, and
/// its own duration is ignored. A leaf with <see cref="DurationDays"/> 0 is a
/// milestone.
/// </summary>
public sealed record ProjectTask
{
    /// <summary>Stable across edits and reordering; dependencies point at it.</summary>
    public required int Id { get; init; }

    public string Name { get; init; } = "";

    /// <summary>Working days. 0 makes a milestone.</summary>
    public int DurationDays { get; init; } = 1;

    /// <summary>0 is top level; each step in is one more.</summary>
    public int OutlineLevel { get; init; }

    public ImmutableArray<Dependency> Dependencies { get; init; } = [];

    /// <summary>A pinned earliest start. Null: as soon as the project and the dependencies allow.</summary>
    public DateOnly? StartNoEarlierThan { get; init; }

    public int PercentComplete { get; init; }

    public string Notes { get; init; } = "";

    public WorkStatus Status { get; init; } = WorkStatus.NotStarted;

    public bool IsMilestone => DurationDays == 0;

    public bool Equals(ProjectTask? other) =>
        other is not null &&
        Id == other.Id &&
        Name == other.Name &&
        DurationDays == other.DurationDays &&
        OutlineLevel == other.OutlineLevel &&
        Dependencies.SequenceEqual(other.Dependencies) &&
        StartNoEarlierThan == other.StartNoEarlierThan &&
        PercentComplete == other.PercentComplete &&
        Notes == other.Notes &&
        Status == other.Status;

    public override int GetHashCode() => HashCode.Combine(Id, Name, DurationDays, OutlineLevel, StartNoEarlierThan, Status);
}

/// <summary>The whole plan: its start, its non-working days and its rows in order.</summary>
public sealed record Project
{
    public string Name { get; init; } = "Untitled project";

    /// <summary>No task starts before this day.</summary>
    public required DateOnly Start { get; init; }

    /// <summary>Non-working weekdays (weekends are always off).</summary>
    public ImmutableSortedSet<DateOnly> Holidays { get; init; } = [];

    public ImmutableList<ProjectTask> Tasks { get; init; } = [];

    /// <summary>Optional target finish; the chart marks it and flags a plan that runs past it.</summary>
    public DateOnly? Deadline { get; init; }

    /// <summary>One more than the largest task id.</summary>
    public int NextTaskId => Tasks.Count == 0 ? 1 : Tasks.Max(t => t.Id) + 1;

    public int IndexOf(int taskId) => Tasks.FindIndex(t => t.Id == taskId);

    /// <summary>True when the row at <paramref name="index"/> has rows under it.</summary>
    public bool IsSummaryAt(int index) =>
        index + 1 < Tasks.Count && Tasks[index + 1].OutlineLevel > Tasks[index].OutlineLevel;

    /// <summary>
    /// The status of the row at <paramref name="index"/>. For a summary, worked
    /// out from the tasks under it, leaving out cancelled ones: Done when all are
    /// done, Started when any is started or done, else Not started. A summary
    /// whose tasks are all cancelled is Cancelled.
    /// </summary>
    public WorkStatus StatusAt(int index)
    {
        if (!IsSummaryAt(index)) return Tasks[index].Status;
        var level = Tasks[index].OutlineLevel;
        var under = new List<WorkStatus>();
        for (var i = index + 1; i < Tasks.Count && Tasks[i].OutlineLevel > level; i++)
        {
            if (!IsSummaryAt(i) && Tasks[i].Status != WorkStatus.Cancelled) under.Add(Tasks[i].Status);
        }
        if (under.Count == 0) return WorkStatus.Cancelled;
        if (under.All(s => s == WorkStatus.Done)) return WorkStatus.Done;
        if (under.Any(s => s != WorkStatus.NotStarted)) return WorkStatus.Started;
        return WorkStatus.NotStarted;
    }

    /// <summary>A new project with one task, starting <paramref name="start"/> (default today).</summary>
    public static Project Blank(DateOnly? start = null) => new()
    {
        Name = "Untitled project",
        Start = start ?? DateOnly.FromDateTime(DateTime.Now),
        Tasks = [new ProjectTask { Id = 1, Name = "New task" }],
    };
}
