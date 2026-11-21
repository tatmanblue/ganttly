using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Ganttly.App.Gantt;
using Ganttly.State;

namespace Ganttly.App.Tests;

/// <summary>
/// Pictures for the docs. Skipped unless GANTTLY_SCREENSHOTS names a folder:
/// <c>GANTTLY_SCREENSHOTS=../docs/images scripts/test.sh</c> writes the window
/// (sample.png) and the PNG export of the sample (sample-export.png) there.
/// </summary>
public class ScreenshotTests
{
    private static readonly string? Folder = Environment.GetEnvironmentVariable("GANTTLY_SCREENSHOTS");

    [AvaloniaFact]
    public void The_window_and_the_export_of_the_sample()
    {
        Assert.SkipWhen(string.IsNullOrEmpty(Folder), "Set GANTTLY_SCREENSHOTS to a folder to write the pictures.");
        Directory.CreateDirectory(Folder!);
        var c = new ProjectController(SampleProject.Load());
        c.Select(6);
        var w = TestApp.Open(c, width: 1440, height: 860);
        using (var frame = w.CaptureRenderedFrame())
        {
            Assert.NotNull(frame);
            frame.Save(Path.Combine(Folder!, "sample.png"), PngBitmapEncoderOptions.Default);
        }
        File.WriteAllBytes(Path.Combine(Folder!, "sample-export.png"), PngExport.Render(new GanttLayout(c.Schedule), pixelRatio: 1));
    }
}
