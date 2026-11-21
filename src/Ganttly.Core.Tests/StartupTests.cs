using Ganttly.IO;

namespace Ganttly.Core.Tests;

public sealed class StartupTests : IDisposable
{
    private readonly string _tmp = Directory.CreateTempSubdirectory("ganttly_test").FullName;
    private readonly AppSettings _settings;
    private readonly Project _sample = new() { Name = "The sample", Start = new DateOnly(2026, 11, 2) };

    public StartupTests() => _settings = new AppSettings(Path.Combine(_tmp, "settings"));

    public void Dispose() => Directory.Delete(_tmp, recursive: true);

    private StartupProject Start() => Startup.Load(_settings, () => _sample);

    [Fact]
    public void A_fresh_start_nothing_remembered_opens_the_sample()
    {
        var s = Start();
        Assert.Equal("The sample", s.Project.Name);
        Assert.Null(s.Path);
        Assert.Null(s.Notice);
    }

    [Fact]
    public void After_a_project_is_opened_or_saved_the_next_start_reopens_it()
    {
        var file = Path.Combine(_tmp, "plan.ganttly");
        File.WriteAllText(file, ProjectFile.Encode(SampleProject.Load()));
        _settings.RememberProject(file);
        Assert.Equal(file, new AppSettings(_settings.Directory).LastProjectPath); // kept on disk
        var s = Start();
        Assert.Equal("Website relaunch", s.Project.Name);
        Assert.Equal(file, s.Path);
        Assert.Null(s.Notice);
    }

    [Fact]
    public void A_remembered_file_that_is_gone_or_damaged_falls_back_to_the_sample_says_so_and_is_forgotten()
    {
        _settings.RememberProject(Path.Combine(_tmp, "gone.ganttly"));
        var s = Start();
        Assert.Equal("The sample", s.Project.Name);
        Assert.Contains("gone.ganttly", s.Notice);
        Assert.Null(_settings.LastProjectPath);

        var bad = Path.Combine(_tmp, "bad.ganttly");
        File.WriteAllText(bad, "not json");
        _settings.RememberProject(bad);
        s = Start();
        Assert.Equal("The sample", s.Project.Name);
        Assert.Contains("bad.ganttly", s.Notice);
    }

    [Fact]
    public void A_damaged_settings_file_is_ignored()
    {
        Directory.CreateDirectory(_settings.Directory);
        File.WriteAllText(Path.Combine(_settings.Directory, "settings.json"), "{oops");
        Assert.Null(_settings.LastProjectPath);
        _settings.RememberProject("/x.ganttly");
        Assert.Equal("/x.ganttly", _settings.LastProjectPath);
    }

    [Fact]
    public void Saving_the_grid_keeps_the_last_project()
    {
        _settings.RememberProject("/plans/a.ganttly");
        _settings.RememberGrid(new Dictionary<string, double> { ["name"] = 300 });
        Assert.Equal("/plans/a.ganttly", _settings.LastProjectPath);
        Assert.Null(_settings.GridWidth);
        Assert.Equal(300, (double)_settings.GridColumns!["name"]!);
        _settings.RememberGrid(new Dictionary<string, double> { ["name"] = 300 }, 500);
        Assert.Equal(500, _settings.GridWidth);
    }
}
