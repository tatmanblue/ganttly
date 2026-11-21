using System.Text.Json.Nodes;
using Ganttly.IO;

namespace Ganttly.Core.Tests;

public class TaskStatusTests
{
    private const WorkStatus N = WorkStatus.NotStarted, S = WorkStatus.Started, D = WorkStatus.Done, X = WorkStatus.Cancelled;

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
        Assert.Equal(N, Plan(N, N).StatusAt(0));
        Assert.Equal(S, Plan(N, S).StatusAt(0));
        Assert.Equal(S, Plan(N, D).StatusAt(0)); // some work is done, so it has started
        Assert.Equal(D, Plan(D, D).StatusAt(0));
        Assert.Equal(D, Plan(D, X).StatusAt(0)); // cancelled tasks are left out
        Assert.Equal(N, Plan(N, X).StatusAt(0));
        Assert.Equal(X, Plan(X, X).StatusAt(0));
        Assert.Equal(S, Plan(S, X).StatusAt(1)); // a leaf has its own status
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
                new ProjectTask { Id = 2, Name = "Middle", OutlineLevel = 1, Status = N },
                new ProjectTask { Id = 3, Name = "Leaf A", OutlineLevel = 2, Status = D },
                new ProjectTask { Id = 4, Name = "Leaf B", OutlineLevel = 1, Status = D },
            ],
        };
        Assert.Equal(D, p.StatusAt(0));
        Assert.Equal(D, p.StatusAt(1));
    }

    [Fact]
    public void Status_is_saved_left_out_when_not_started_and_an_unknown_value_reads_as_not_started()
    {
        var p = new Project
        {
            Name = "P",
            Start = new DateOnly(2026, 11, 2),
            Tasks = [new ProjectTask { Id = 1, Name = "A", Status = X }, new ProjectTask { Id = 2, Name = "B" }],
        };
        var json = ProjectFile.ToJson(p);
        var tasks = json["tasks"]!.AsArray();
        Assert.Equal("cancelled", (string?)tasks[0]!["status"]);
        Assert.False(tasks[1]!.AsObject().ContainsKey("status"));
        Assert.Equal([X, N], ProjectFile.Decode(ProjectFile.Encode(p)).Tasks.Select(t => t.Status));

        tasks[0]!["status"] = "paused";
        Assert.Equal(N, ProjectFile.FromJson(JsonNode.Parse(json.ToJsonString())!.AsObject()).Tasks[0].Status);
    }
}
