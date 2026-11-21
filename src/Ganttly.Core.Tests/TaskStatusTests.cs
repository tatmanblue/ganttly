using System.Text.Json.Nodes;
using Ganttly.IO;

namespace Ganttly.Core.Tests;

public class TaskStatusTests
{
    private const WorkStatus NOT_STARTED = WorkStatus.NotStarted, STARTED = WorkStatus.Started, DONE = WorkStatus.Done, CANCELLED = WorkStatus.Cancelled;

    private static Project Plan(params WorkStatus[] under) => new()
    {
        Name = "P",
        Start = new DateOnly(2026, 11, 2),
        Tasks =
        [
            new ProjectTask { Id = 1, Name = "Summary", Status = WorkStatus.Done }, // its own status is ignored
            .. under.Select((s, i) => new ProjectTask { Id = i + 2, Name = $"T{i}", OutlineLevel = 1, Status = s }),
        ],
    };

    [Fact]
    public void A_summarys_status_comes_from_the_tasks_under_it()
    {
        Assert.Equal(NOT_STARTED, Plan(NOT_STARTED, NOT_STARTED).StatusAt(0));
        Assert.Equal(STARTED, Plan(NOT_STARTED, STARTED).StatusAt(0));
        Assert.Equal(STARTED, Plan(NOT_STARTED, DONE).StatusAt(0)); // some work is done, so it has started
        Assert.Equal(DONE, Plan(DONE, DONE).StatusAt(0));
        Assert.Equal(DONE, Plan(DONE, CANCELLED).StatusAt(0)); // cancelled tasks are left out
        Assert.Equal(NOT_STARTED, Plan(NOT_STARTED, CANCELLED).StatusAt(0));
        Assert.Equal(CANCELLED, Plan(CANCELLED, CANCELLED).StatusAt(0));
        Assert.Equal(STARTED, Plan(STARTED, CANCELLED).StatusAt(1)); // a leaf has its own status
    }

    [Fact]
    public void Nested_summaries_only_the_leaves_count()
    {
        var p = new Project
        {
            Name = "P",
            Start = new DateOnly(2026, 11, 2),
            Tasks =
            [
                new ProjectTask { Id = 1, Name = "Top" },
                new ProjectTask { Id = 2, Name = "Middle", OutlineLevel = 1, Status = NOT_STARTED },
                new ProjectTask { Id = 3, Name = "Leaf A", OutlineLevel = 2, Status = DONE },
                new ProjectTask { Id = 4, Name = "Leaf B", OutlineLevel = 1, Status = DONE },
            ],
        };
        Assert.Equal(DONE, p.StatusAt(0));
        Assert.Equal(DONE, p.StatusAt(1));
    }

    [Fact]
    public void Status_is_saved_left_out_when_not_started_and_an_unknown_value_reads_as_not_started()
    {
        var p = new Project
        {
            Name = "P",
            Start = new DateOnly(2026, 11, 2),
            Tasks = [new ProjectTask { Id = 1, Name = "A", Status = CANCELLED }, new ProjectTask { Id = 2, Name = "B" }],
        };
        var json = ProjectFile.ToJson(p);
        var tasks = json["tasks"]!.AsArray();
        Assert.Equal("cancelled", (string?)tasks[0]!["status"]);
        Assert.False(tasks[1]!.AsObject().ContainsKey("status"));
        Assert.Equal([CANCELLED, NOT_STARTED], ProjectFile.Decode(ProjectFile.Encode(p)).Tasks.Select(t => t.Status));

        tasks[0]!["status"] = "paused";
        Assert.Equal(NOT_STARTED, ProjectFile.FromJson(JsonNode.Parse(json.ToJsonString())!.AsObject()).Tasks[0].Status);
    }
}
