using System.Collections.Frozen;
using Ganttly.Model;

namespace Ganttly.Engine;

/// <summary>A task's computed dates, both inclusive working days.</summary>
/// <param name="Problem">
/// Why the dates couldn't be worked out normally (a circular or unknown
/// dependency), or null.
/// </param>
public sealed record TaskDates(DateOnly Start, DateOnly Finish, bool IsSummary = false, bool IsMilestone = false, string? Problem = null);

/// <summary>
/// The computed plan. It is rebuilt from the <see cref="Project"/> after every
/// edit; it is never edited or saved itself.
/// </summary>
public sealed class Schedule
{
    internal Schedule(Project project, WorkCalendar calendar, FrozenDictionary<int, TaskDates> dates)
    {
        Project = project;
        Calendar = calendar;
        Dates = dates;
        Start = dates.Values.Aggregate(project.Start, (m, d) => d.Start < m ? d.Start : m);
        Finish = dates.Values.Aggregate(project.Start, (m, d) => d.Finish > m ? d.Finish : m);
    }

    public Project Project { get; }
    public WorkCalendar Calendar { get; }

    /// <summary>By task id.</summary>
    public IReadOnlyDictionary<int, TaskDates> Dates { get; }

    public DateOnly Start { get; }
    public DateOnly Finish { get; }

    /// <summary>True when a deadline is set and the plan finishes after it.</summary>
    public bool IsLate => Project.Deadline is { } d && Finish > d;

    public TaskDates this[int taskId] => Dates[taskId];
}

/// <summary>
/// Works out every task's dates.
/// <para>Rules (finish-to-start only):</para>
/// <list type="bullet">
/// <item>A leaf starts on the first working day that is on or after the project
/// start, its own "start no earlier than", every ancestor's constraints, and the
/// day after each predecessor finishes (plus lag). It lasts its duration in
/// working days.</item>
/// <item>A milestone (duration 0) sits on the day its latest predecessor
/// finishes, or on its earliest allowed day when it has none.</item>
/// <item>A summary spans its rows. Its own dependencies and "start no earlier
/// than" hold back every row under it.</item>
/// <item>A circular or unknown dependency is reported on the task and otherwise
/// ignored, so one bad link never blanks the chart.</item>
/// </list>
/// </summary>
public static class Scheduler
{
    public static Schedule Compute(Project project) => new Run(project).Execute();

    private sealed class Run(Project p)
    {
        private readonly WorkCalendar _cal = new(p.Holidays);
        private readonly Dictionary<int, TaskDates> _done = [];
        private readonly HashSet<int> _visiting = [];
        private readonly Dictionary<int, int> _indexById = p.Tasks
            .Select((t, i) => (t.Id, i))
            .DistinctBy(x => x.Id)
            .ToDictionary(x => x.Id, x => x.i);

        public Schedule Execute()
        {
            foreach (var t in p.Tasks) Dates(t.Id);
            return new Schedule(p, _cal, _done.ToFrozenDictionary());
        }

        /// <summary>The rows directly or indirectly under the row at index.</summary>
        private IEnumerable<int> Descendants(int index)
        {
            var level = p.Tasks[index].OutlineLevel;
            for (var i = index + 1; i < p.Tasks.Count && p.Tasks[i].OutlineLevel > level; i++) yield return i;
        }

        /// <summary>The summaries above the row at index, nearest first.</summary>
        private IEnumerable<int> Ancestors(int index)
        {
            var level = p.Tasks[index].OutlineLevel;
            for (var i = index - 1; i >= 0 && level > 0; i--)
            {
                if (p.Tasks[i].OutlineLevel < level)
                {
                    yield return i;
                    level = p.Tasks[i].OutlineLevel;
                }
            }
        }

        private TaskDates Dates(int id)
        {
            if (_done.TryGetValue(id, out var known)) return known;
            var index = _indexById[id];
            var task = p.Tasks[index];
            // Reached again while working it out: a loop. The caller reports it.
            if (!_visiting.Add(id)) throw new CircularException();
            try
            {
                var result = p.IsSummaryAt(index) ? Summary(index) : Leaf(index, task);
                _done[id] = result;
                return result;
            }
            finally
            {
                _visiting.Remove(id);
            }
        }

        private TaskDates Summary(int index)
        {
            DateOnly? start = null, finish = null;
            foreach (var i in Descendants(index))
            {
                var d = Dates(p.Tasks[i].Id);
                if (start is null || d.Start < start) start = d.Start;
                if (finish is null || d.Finish > finish) finish = d.Finish;
            }
            // The summary's own links are applied to its rows; check them here too so a bad one shows.
            var (_, problem) = Earliest(p.Tasks[index], []);
            return new TaskDates(start!.Value, finish!.Value, IsSummary: true, Problem: problem);
        }

        private TaskDates Leaf(int index, ProjectTask task)
        {
            var problems = new List<string>();
            var (earliest, _) = Earliest(task, problems);
            foreach (var a in Ancestors(index))
            {
                var (fromAncestor, _) = Earliest(p.Tasks[a], problems);
                if (fromAncestor > earliest) earliest = fromAncestor;
            }
            var problem = problems.Count == 0 ? null : string.Join("; ", problems.Distinct());
            var start = _cal.OnOrAfter(earliest);
            return task.IsMilestone
                ? new TaskDates(start, start, IsMilestone: true, Problem: problem)
                : new TaskDates(start, _cal.AddWorkdays(start, task.DurationDays - 1), Problem: problem);
        }

        /// <summary>The earliest day the task's own start rules allow, and any problem with them.</summary>
        private (DateOnly Earliest, string? Problem) Earliest(ProjectTask task, List<string> problems)
        {
            var earliest = p.Start;
            if (task.StartNoEarlierThan is { } pinned && pinned > earliest) earliest = pinned;
            string? problem = null;
            foreach (var dep in task.Dependencies)
            {
                if (dep.TaskId == task.Id || !_indexById.ContainsKey(dep.TaskId))
                {
                    problem = dep.TaskId == task.Id ? "Depends on itself" : $"Unknown predecessor {dep.TaskId}";
                    problems.Add(problem);
                    continue;
                }
                TaskDates pred;
                try
                {
                    pred = Dates(dep.TaskId);
                }
                catch (CircularException)
                {
                    problem = $"Circular dependency on {dep.TaskId}";
                    problems.Add(problem);
                    continue;
                }
                // After a predecessor that takes time: the next working day. A milestone
                // that follows other work marks the end of its day, so the same applies;
                // a free-standing milestone marks the start of its day. A milestone
                // successor sits on the day the predecessor ends.
                var predTask = p.Tasks[_indexById[dep.TaskId]];
                var startOfDayMarker = pred.IsMilestone && predTask.Dependencies.IsEmpty;
                var next = task.IsMilestone || startOfDayMarker ? pred.Finish : _cal.AddWorkdays(pred.Finish, 1);
                var allowed = dep.LagDays == 0 ? next : _cal.AddWorkdays(next, dep.LagDays);
                if (allowed > earliest) earliest = allowed;
            }
            return (earliest, problem);
        }
    }

    private sealed class CircularException : Exception;
}
