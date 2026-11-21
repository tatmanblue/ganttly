using Ganttly.IO;

namespace Ganttly.Model;

/// <summary>
/// The example project the app opens with: a normal <c>.ganttly</c> file
/// (Samples/website-relaunch.ganttly) embedded in this assembly and loaded like
/// any project.
/// </summary>
public static class SampleProject
{
    private const string RESOURCE_NAME = "Ganttly.Samples.website-relaunch.ganttly";

    /// <summary>The sample file's text.</summary>
    public static string Text()
    {
        using var stream = typeof(SampleProject).Assembly.GetManifestResourceStream(RESOURCE_NAME)
            ?? throw new InvalidOperationException($"Missing resource {RESOURCE_NAME}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>The bundled sample, or a blank project if it can't be read.</summary>
    public static Project Load()
    {
        try
        {
            return ProjectFile.Decode(Text());
        }
        catch (Exception e) when (e is ProjectFileException or InvalidOperationException)
        {
            return Project.Blank();
        }
    }
}
