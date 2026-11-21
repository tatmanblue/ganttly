using Ganttly.Engine;

namespace Ganttly.Core.Tests;

public class WorkCalendarTests
{
    private readonly WorkCalendar _cal = new([D(2026, 11, 26), D(2026, 11, 27)]);

    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    [Fact]
    public void Weekends_and_holidays_are_off()
    {
        Assert.True(_cal.IsWorkday(D(2026, 10, 30))); // Fri
        Assert.False(_cal.IsWorkday(D(2026, 10, 31))); // Sat
        Assert.False(_cal.IsWorkday(D(2026, 11, 26))); // Thanksgiving
    }

    [Fact]
    public void AddWorkdays_works_like_Excel_WORKDAY()
    {
        Assert.Equal(D(2026, 11, 2), _cal.AddWorkdays(D(2026, 10, 30), 1));
        Assert.Equal(D(2026, 12, 1), _cal.AddWorkdays(D(2026, 11, 23), 4)); // over Thanksgiving
        Assert.Equal(D(2026, 11, 20), _cal.AddWorkdays(D(2026, 11, 23), -1));
        Assert.Equal(D(2026, 11, 23), _cal.AddWorkdays(D(2026, 11, 23), 0));
    }

    [Fact]
    public void WorkdaysBetween_works_like_NETWORKDAYS()
    {
        Assert.Equal(5, _cal.WorkdaysBetween(D(2026, 11, 23), D(2026, 12, 1)));
        Assert.Equal(D(2026, 11, 2), _cal.OnOrAfter(D(2026, 10, 31)));
    }
}

public class SchedulerTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static ProjectTask T(int id, string name, int days = 1, int level = 0, DateOnly? pin = null, params Dependency[] deps) =>
        new() { Id = id, Name = name, DurationDays = days, OutlineLevel = level, StartNoEarlierThan = pin, Dependencies = [.. deps] };

    private static Schedule Plan(IEnumerable<DateOnly>? holidays = null, params ProjectTask[] tasks) =>
        Scheduler.Compute(new Project { Name = "t", Start = D(2026, 11, 2), Holidays = [.. holidays ?? []], Tasks = [.. tasks] });

    [Fact]
    public void A_task_starts_at_the_project_start_and_lasts_its_working_days()
    {
        var s = Plan(null, T(1, "a", 3));
        Assert.Equal(D(2026, 11, 2), s[1].Start);
        Assert.Equal(D(2026, 11, 4), s[1].Finish);
    }

    [Fact]
    public void A_successor_starts_the_working_day_after_its_predecessor_plus_lag()
    {
        var s = Plan(null,
            T(1, "a", 5), // Mon-Fri
            T(2, "b", deps: new Dependency(1)),
            T(3, "c", deps: new Dependency(1, 2)),
            T(4, "d", deps: new Dependency(1, -2)));
        Assert.Equal(D(2026, 11, 9), s[2].Start);
        Assert.Equal(D(2026, 11, 11), s[3].Start);
        Assert.Equal(D(2026, 11, 5), s[4].Start);
    }

    [Fact]
    public void A_pinned_start_holds_a_task_back_but_never_pulls_it_earlier()
    {
        var s = Plan(null,
            T(1, "a", pin: D(2026, 11, 7)), // Sat: next working day
            T(2, "b", pin: D(2026, 10, 1)));
        Assert.Equal(D(2026, 11, 9), s[1].Start);
        Assert.Equal(D(2026, 11, 2), s[2].Start);
    }

    [Fact]
    public void Milestones_after_work_sit_on_its_last_day_and_the_next_task_starts_the_day_after()
    {
        var s = Plan(null,
            T(1, "build", 5),
            T(2, "done", 0, deps: new Dependency(1)),
            T(3, "next", deps: new Dependency(2)),
            T(4, "kickoff", 0),
            T(5, "first", deps: new Dependency(4)));
        Assert.Equal(D(2026, 11, 6), s[2].Start);
        Assert.True(s[2].IsMilestone);
        Assert.Equal(D(2026, 11, 9), s[3].Start);
        // A free-standing milestone marks the start of its day.
        Assert.Equal(D(2026, 11, 2), s[5].Start);
    }

    [Fact]
    public void A_summary_spans_its_rows_and_its_own_links_hold_back_every_row_under_it()
    {
        var s = Plan(null,
            T(1, "first", 3),
            T(2, "phase", deps: new Dependency(1)),
            T(3, "x", 2, level: 1),
            T(4, "y", 1, level: 1, deps: new Dependency(3)));
        Assert.True(s[2].IsSummary);
        Assert.Equal(D(2026, 11, 5), s[3].Start);
        Assert.Equal(D(2026, 11, 5), s[2].Start);
        Assert.Equal(D(2026, 11, 9), s[2].Finish);
    }

    [Fact]
    public void Holidays_move_the_work()
    {
        var s = Plan([D(2026, 11, 26), D(2026, 11, 27)], T(1, "a", 3, pin: D(2026, 11, 25)));
        Assert.Equal(D(2026, 12, 1), s[1].Finish);
    }

    [Fact]
    public void Circular_self_and_unknown_links_are_reported_not_fatal()
    {
        var s = Plan(null,
            T(1, "a", deps: new Dependency(2)),
            T(2, "b", deps: new Dependency(1)),
            T(3, "c", deps: new Dependency(3)),
            T(4, "d", deps: new Dependency(99)));
        Assert.Contains("Circular", Assert.Single(new[] { s[1].Problem, s[2].Problem }.OfType<string>()));
        Assert.Equal("Depends on itself", s[3].Problem);
        Assert.Equal("Unknown predecessor 99", s[4].Problem);
        Assert.Equal(D(2026, 11, 2), s[4].Start);
    }

    [Fact]
    public void The_sample_schedules_as_planned_go_live_Fri_12_18_on_the_deadline()
    {
        var s = Scheduler.Compute(SampleProject.Load());
        TaskDates Of(string name) => s[s.Project.Tasks.First(t => t.Name == name).Id];
        Assert.Equal(D(2026, 11, 4), Of("Requirements signed off").Start);
        Assert.Equal(D(2026, 11, 5), Of("Information architecture").Start);
        Assert.Equal(D(2026, 11, 30), Of("Page templates and components").Finish); // over Thanksgiving
        Assert.Equal(D(2026, 12, 7), Of("Migrate content").Start);
        Assert.Equal(D(2026, 12, 18), Of("Go live").Start);
        Assert.Equal(D(2026, 12, 21), Of("Launch announcement").Start);
        Assert.True(s[1].IsSummary);
        Assert.True(s.IsLate, "the announcement runs past the deadline");
    }
}
