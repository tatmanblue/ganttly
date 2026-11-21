namespace Ganttly.Model;

/// <summary>A status's label on screen and its value in the file.</summary>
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
