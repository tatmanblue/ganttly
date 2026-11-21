namespace Ganttly.Model;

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
