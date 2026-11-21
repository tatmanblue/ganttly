using Ganttly.IO;
using Ganttly.State;

namespace Ganttly.Core.Tests;

public class ProjectControllerTests
{
    private static DateOnly Day(int y, int m, int d) => new(y, m, d);

    private static ProjectController Three() => new(new Project
    {
        Name = "p",
        Start = Day(2026, 11, 2),
        Tasks =
        [
            new ProjectTask { Id = 1, Name = "a", DurationDays = 2 },
            new ProjectTask { Id = 2, Name = "b", Dependencies = [new Dependency(1)] },
            new ProjectTask { Id = 3, Name = "c", Dependencies = [new Dependency(2)] },
        ],
    });

    [Fact]
    public void An_edit_recomputes_the_schedule_marks_the_project_edited_and_can_be_undone_and_redone()
    {
        var c = Three();
        var changes = 0;
        c.Changed += (_, _) => changes++;
        Assert.Equal(Day(2026, 11, 5), c.Schedule[3].Start);
        c.UpdateTask(0, t => t with { DurationDays = 4 });
        Assert.Equal(Day(2026, 11, 9), c.Schedule[3].Start);
        Assert.True(c.IsDirty);
        Assert.Equal(1, changes);
        c.Undo();
        Assert.Equal(Day(2026, 11, 5), c.Schedule[3].Start);
        c.Redo();
        Assert.Equal(Day(2026, 11, 9), c.Schedule[3].Start);
    }

    [Fact]
    public void An_edit_that_changes_nothing_is_not_an_undo_step()
    {
        var c = Three();
        c.UpdateTask(0, t => t with { Name = "a" });
        Assert.False(c.CanUndo);
        Assert.False(c.IsDirty);
    }

    [Fact]
    public void Deleting_a_task_removes_the_links_to_it()
    {
        var c = Three();
        c.DeleteTask(1);
        Assert.Equal([1, 3], c.Project.Tasks.Select(t => t.Id));
        Assert.Empty(c.Project.Tasks[1].Dependencies);
    }

    [Fact]
    public void Add_indent_outdent_and_move_keep_blocks_together()
    {
        var c = Three();
        c.AddTask(after: 0);
        Assert.Equal(4, c.Project.Tasks[1].Id);
        Assert.Equal(1, c.Selected);
        c.Indent(1);
        Assert.Equal(1, c.Project.Tasks[1].OutlineLevel);
        Assert.True(c.Project.IsSummaryAt(0));
        Assert.False(c.CanIndent(1), "already one level under the row above");
        c.MoveDown(0); // the a-block (a + its child) moves below b
        Assert.Equal([2, 1, 4, 3], c.Project.Tasks.Select(t => t.Id));
        Assert.Equal(1, c.Selected);
        c.Outdent(2);
        Assert.Equal(0, c.Project.Tasks[2].OutlineLevel);
        c.MoveUp(1);
        Assert.Equal([1, 2, 4, 3], c.Project.Tasks.Select(t => t.Id));
    }

    [Fact]
    public void Predecessor_text_ids_with_optional_lag()
    {
        Assert.Equal([new Dependency(2), new Dependency(5, 3), new Dependency(7, -1)], DependencyText.Parse("2, 5+3 7-1"));
        Assert.Empty(DependencyText.Parse("")!);
        Assert.Null(DependencyText.Parse("two"));
        Assert.Equal("2, 5+3", DependencyText.Format([new Dependency(2), new Dependency(5, 3)]));
    }

    [Fact]
    public void The_date_parser_reads_the_formats_the_Start_column_accepts()
    {
        var near = Day(2026, 11, 2);
        Assert.Equal(Day(2026, 11, 16), DayText.Parse("11/16", near));
        Assert.Equal(Day(2027, 1, 4), DayText.Parse("Mon 1/4", near));
        Assert.Equal(Day(2026, 12, 1), DayText.Parse("2026-12-01", near));
        Assert.Equal(Day(2026, 12, 1), DayText.Parse("12/1/26", near));
        Assert.Null(DayText.Parse("2/30", near));
        Assert.Equal("Mon 11/2", DayText.Format(near));
    }

    [Fact]
    public void The_project_file_round_trips()
    {
        var p = SampleProject.Load();
        var back = ProjectFile.Decode(ProjectFile.Encode(p));
        Assert.Equal(ProjectFile.Encode(p), ProjectFile.Encode(back));
        Assert.Contains(Day(2026, 11, 26), back.Holidays);
        Assert.Equal(Day(2026, 12, 18), back.Deadline);
        Assert.Equal(p.Tasks, back.Tasks);
    }

    [Fact]
    public void A_bad_or_newer_file_is_refused_with_a_message()
    {
        Assert.Throws<ProjectFileException>(() => ProjectFile.Decode("nope"));
        var newer = Assert.Throws<ProjectFileException>(() => ProjectFile.Decode("""{"format":"ganttly","version":99}"""));
        Assert.Contains("newer", newer.Message);
        Assert.Throws<ProjectFileException>(() => ProjectFile.Decode("""{"format":"ganttly","version":1,"start":"11/2","tasks":[]}"""));
        Assert.Throws<ProjectFileException>(() => ProjectFile.Decode("""{"format":"ganttly","version":1,"start":"2026-02-30"}"""));
        Assert.Throws<ProjectFileException>(() => ProjectFile.Decode("""{"format":"ganttly","version":1,"start":"2026-11-02","tasks":[{"id":"one"}]}"""));
        Assert.Throws<ProjectFileException>(() => ProjectFile.Decode("""{"format":"ganttly","version":1,"start":"2026-11-02","tasks":[{"id":1},{"id":1}]}"""));
    }

    [Fact]
    public void Defaults_are_left_out_and_lagged_links_are_objects()
    {
        var p = new Project
        {
            Name = "P",
            Start = Day(2026, 11, 2),
            Tasks =
            [
                new ProjectTask { Id = 1, Name = "a" },
                new ProjectTask { Id = 2, Name = "b", OutlineLevel = 1, Dependencies = [new Dependency(1), new Dependency(1, 2)], Notes = "café" },
            ],
        };
        var text = ProjectFile.Encode(p);
        Assert.DoesNotContain("deadline", text);
        Assert.DoesNotContain("percentComplete", text);
        Assert.Contains("café", text);
        var deps = ProjectFile.ToJson(p)["tasks"]![1]!["dependsOn"]!.ToJsonString();
        Assert.Equal("""[1,{"id":1,"lag":2}]""", deps);
    }
}
