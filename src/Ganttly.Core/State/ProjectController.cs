using System.Collections.Immutable;
using Ganttly.Engine;
using Ganttly.Model;

namespace Ganttly.State;

/// <summary>
/// The open project and everything the screens need about it: the computed
/// schedule, the selected row, undo/redo and whether there are unsaved edits.
/// <para>
/// Every edit replaces the (immutable) <see cref="Project"/>, recomputes
/// <see cref="Schedule"/> and raises <see cref="Changed"/>, so the grid and the
/// chart always show the same plan.
/// </para>
/// </summary>
public sealed class ProjectController
{
    private const int UNDO_LIMIT = 200;

    private readonly List<Project> undoStack = [];
    private readonly List<Project> redoStack = [];

    public ProjectController(Project? project = null)
    {
        Project = project ?? Project.Blank();
        Schedule = Scheduler.Compute(Project);
    }

    /// <summary>Raised after every change: an edit, undo/redo, a file opened or saved, a new selection.</summary>
    public event EventHandler? Changed;

    public Project Project { get; private set; }
    public Schedule Schedule { get; private set; }
    public string? FilePath { get; private set; }
    public bool IsDirty { get; private set; }
    public bool CanUndo => undoStack.Count > 0;
    public bool CanRedo => redoStack.Count > 0;

    /// <summary>The selected row index, or null.</summary>
    public int? Selected { get; private set; }

    private void Notify() => Changed?.Invoke(this, EventArgs.Empty);

    public void Select(int? index)
    {
        if (index == Selected) return;
        Selected = index is null || index < 0 || index >= Project.Tasks.Count ? null : index;
        Notify();
    }

    // ---- files ----------------------------------------------------------------

    public void NewProject() => ReplaceAll(Project.Blank(), path: null);

    public void Opened(Project p, string path) => ReplaceAll(p, path);

    public void Saved(string path)
    {
        FilePath = path;
        IsDirty = false;
        Notify();
    }

    private void ReplaceAll(Project p, string? path)
    {
        Project = p;
        Schedule = Scheduler.Compute(p);
        undoStack.Clear();
        redoStack.Clear();
        FilePath = path;
        IsDirty = false;
        Selected = p.Tasks.Count == 0 ? null : 0;
        Notify();
    }

    // ---- undo -----------------------------------------------------------------

    private void Apply(Project next, int? select = null)
    {
        undoStack.Add(Project);
        if (undoStack.Count > UNDO_LIMIT) undoStack.RemoveAt(0);
        redoStack.Clear();
        Set(next, select);
    }

    private void Set(Project next, int? select = null)
    {
        Project = next;
        Schedule = Scheduler.Compute(next);
        IsDirty = true;
        if (select is not null)
        {
            Selected = select;
        }
        else if (Selected >= next.Tasks.Count)
        {
            Selected = next.Tasks.Count == 0 ? null : next.Tasks.Count - 1;
        }
        Notify();
    }

    public void Undo()
    {
        if (undoStack.Count == 0) return;
        redoStack.Add(Project);
        var previous = undoStack[^1];
        undoStack.RemoveAt(undoStack.Count - 1);
        Set(previous);
    }

    public void Redo()
    {
        if (redoStack.Count == 0) return;
        undoStack.Add(Project);
        var next = redoStack[^1];
        redoStack.RemoveAt(redoStack.Count - 1);
        Set(next);
    }

    // ---- project edits --------------------------------------------------------

    /// <summary>Changes the project's settings. A null argument leaves that setting as it is.</summary>
    public void UpdateProject(string? name = null, DateOnly? start = null, DateOnly? deadline = null,
        bool clearDeadline = false, IEnumerable<DateOnly>? holidays = null)
    {
        Apply(Project with
        {
            Name = name ?? Project.Name,
            Start = start ?? Project.Start,
            Deadline = clearDeadline ? null : deadline ?? Project.Deadline,
            Holidays = holidays is null ? Project.Holidays : [.. holidays],
        });
    }

    // ---- task edits -----------------------------------------------------------

    /// <summary>Replaces the row at <paramref name="index"/> with what <paramref name="change"/> returns. No change, no undo step.</summary>
    public void UpdateTask(int index, Func<ProjectTask, ProjectTask> change)
    {
        var old = Project.Tasks[index];
        var updated = change(old);
        if (updated == old) return;
        Apply(Project with { Tasks = Project.Tasks.SetItem(index, updated) });
    }

    /// <summary>Adds a task below <paramref name="after"/> (or at the end), at the same outline level, and selects it.</summary>
    public void AddTask(int? after = null)
    {
        var tasks = Project.Tasks;
        var at = after is { } a ? EndOfBlock(a) + 1 : tasks.Count;
        var level = after is { } b && tasks.Count > 0 ? tasks[b].OutlineLevel : 0;
        var task = new ProjectTask { Id = Project.NextTaskId, Name = "New task", OutlineLevel = level };
        Apply(Project with { Tasks = tasks.Insert(at, task) }, select: at);
    }

    /// <summary>Deletes the row at <paramref name="index"/> with the rows under it, and every link to them.</summary>
    public void DeleteTask(int index)
    {
        var end = EndOfBlock(index);
        var gone = Project.Tasks.Skip(index).Take(end - index + 1).Select(t => t.Id).ToHashSet();
        var tasks = Project.Tasks
            .Where((_, i) => i < index || i > end)
            .Select(t => t.Dependencies.Any(d => gone.Contains(d.TaskId))
                ? t with { Dependencies = [.. t.Dependencies.Where(d => !gone.Contains(d.TaskId))] }
                : t)
            .ToImmutableList();
        int? select = tasks.Count == 0 ? null : Math.Min(index, tasks.Count - 1);
        Apply(Project with { Tasks = tasks }, select);
        if (tasks.Count == 0) Selected = null;
    }

    /// <summary>
    /// True when the row at <paramref name="index"/> (with the rows under it) can
    /// move one level in, under the row above: not the first row, and never
    /// more than one level deeper than the row above.
    /// </summary>
    public bool CanIndent(int index) => index > 0 && Project.Tasks[index].OutlineLevel <= Project.Tasks[index - 1].OutlineLevel;

    public bool CanOutdent(int index) => Project.Tasks[index].OutlineLevel > 0;

    public void Indent(int index)
    {
        if (CanIndent(index)) ShiftBlock(index, 1);
    }

    public void Outdent(int index)
    {
        if (CanOutdent(index)) ShiftBlock(index, -1);
    }

    private void ShiftBlock(int index, int by)
    {
        var end = EndOfBlock(index);
        var tasks = Project.Tasks
            .Select((t, i) => i >= index && i <= end ? t with { OutlineLevel = t.OutlineLevel + by } : t)
            .ToImmutableList();
        Apply(Project with { Tasks = tasks }, select: index);
    }

    /// <summary>Moves the row at <paramref name="index"/> (with the rows under it) above the previous block at the same level.</summary>
    public void MoveUp(int index)
    {
        var level = Project.Tasks[index].OutlineLevel;
        var prev = index - 1;
        while (prev >= 0 && Project.Tasks[prev].OutlineLevel > level) prev--;
        if (prev < 0 || Project.Tasks[prev].OutlineLevel < level) return;
        SwapBlocks(prev, index, moved: index);
    }

    /// <summary>Moves the row at <paramref name="index"/> (with the rows under it) below the next block at the same level.</summary>
    public void MoveDown(int index)
    {
        var next = EndOfBlock(index) + 1;
        if (next >= Project.Tasks.Count || Project.Tasks[next].OutlineLevel != Project.Tasks[index].OutlineLevel) return;
        SwapBlocks(index, next, moved: index);
    }

    /// <summary>Swaps the adjacent blocks starting at <paramref name="first"/> and <paramref name="second"/>; the row <paramref name="moved"/> stays selected.</summary>
    private void SwapBlocks(int first, int second, int moved)
    {
        var t = Project.Tasks;
        var secondEnd = EndOfBlock(second);
        var tasks = t.Take(first)
            .Concat(t.Skip(second).Take(secondEnd - second + 1))
            .Concat(t.Skip(first).Take(second - first))
            .Concat(t.Skip(secondEnd + 1))
            .ToImmutableList();
        var movedId = t[moved].Id;
        Apply(Project with { Tasks = tasks }, select: tasks.FindIndex(x => x.Id == movedId));
    }

    /// <summary>The last row of the block that starts at <paramref name="index"/> (itself and the rows under it).</summary>
    private int EndOfBlock(int index)
    {
        var level = Project.Tasks[index].OutlineLevel;
        var end = index;
        while (end + 1 < Project.Tasks.Count && Project.Tasks[end + 1].OutlineLevel > level) end++;
        return end;
    }
}
