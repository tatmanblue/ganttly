using Ganttly.Model;

namespace Ganttly.IO;

/// <summary>What the app opens with.</summary>
/// <param name="Path">The file it came from, or null for the sample.</param>
/// <param name="Notice">A message to show once the window is up (e.g. the last project is gone).</param>
public sealed record StartupProject(Project Project, string? Path = null, string? Notice = null);

public static class Startup
{
    /// <summary>
    /// The last project opened or saved, if it can still be read; otherwise the
    /// sample. A last project that can't be read is forgotten, with a notice.
    /// </summary>
    public static StartupProject Load(AppSettings? settings, Func<Project>? sample = null)
    {
        sample ??= SampleProject.Load;
        var path = settings?.LastProjectPath;
        string? notice = null;
        if (path is not null)
        {
            var name = System.IO.Path.GetFileName(path);
            try
            {
                return new StartupProject(ProjectFile.Decode(File.ReadAllText(path)), path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                notice = $"Couldn't reopen {name}: the file was moved or deleted. Showing the sample instead.";
            }
            catch (ProjectFileException e)
            {
                notice = $"Couldn't reopen {name}: {e.Message} Showing the sample instead.";
            }
            settings!.ForgetProject();
        }
        return new StartupProject(sample(), Notice: notice);
    }
}
