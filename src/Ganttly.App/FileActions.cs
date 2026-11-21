using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Ganttly.App.Dialogs;
using Ganttly.App.Gantt;
using Ganttly.IO;
using Ganttly.State;

namespace Ganttly.App;

/// <summary>
/// New, Open, Save, Save As and Export PNG, with the dialogs they need. A
/// project opened or saved becomes the one the app reopens next time.
/// </summary>
public sealed class FileActions
{
    private readonly Window owner;
    private readonly ProjectController controller;
    private readonly AppSettings? settings;
    private readonly Action<string>? notify;

    /// <param name="notify">Shows a short message (e.g. "Exported plan.png").</param>
    public FileActions(Window owner, ProjectController controller, AppSettings? settings, Action<string>? notify = null)
    {
        this.owner = owner;
        this.controller = controller;
        this.settings = settings;
        this.notify = notify;
    }

    private static readonly FilePickerFileType ProjectType = new("Ganttly project")
    {
        Patterns = [$"*.{ProjectFile.EXTENSION}"],
        AppleUniformTypeIdentifiers = ["public.json", "public.data"],
        MimeTypes = ["application/json"],
    };

    private static readonly FilePickerFileType PngType = new("PNG image")
    {
        Patterns = ["*.png"],
        AppleUniformTypeIdentifiers = ["public.png"],
        MimeTypes = ["image/png"],
    };

    private IStorageProvider Storage => owner.StorageProvider;

    public async Task NewProject()
    {
        if (await OkToDiscard()) controller.NewProject();
    }

    public async Task Open()
    {
        if (!await OkToDiscard()) return;
        var files = await Storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open project",
            AllowMultiple = false,
            FileTypeFilter = [ProjectType, FilePickerFileTypes.All],
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path) return;
        await OpenPath(path);
    }

    /// <summary>Opens the project at <paramref name="path"/>, or says why it can't.</summary>
    public async Task OpenPath(string path)
    {
        var name = Path.GetFileName(path);
        try
        {
            controller.Opened(ProjectFile.Decode(await File.ReadAllTextAsync(path)), path);
            settings?.RememberProject(path);
        }
        catch (ProjectFileException e)
        {
            await DialogWindow.Error(owner, $"Couldn't open {name}", e.Message);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            await DialogWindow.Error(owner, $"Couldn't open {name}", e.Message);
        }
    }

    /// <summary>Saves to the current file, or asks where when there is none. Returns false if the user cancelled or the save failed.</summary>
    public Task<bool> Save() => controller.FilePath is { } path ? Write(path) : SaveAs();

    public async Task<bool> SaveAs()
    {
        var file = await Storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save project",
            SuggestedFileName = $"{PngExport.SafeName(controller.Project.Name)}.{ProjectFile.EXTENSION}",
            DefaultExtension = ProjectFile.EXTENSION,
            FileTypeChoices = [ProjectType],
            ShowOverwritePrompt = true,
        });
        if (file?.TryGetLocalPath() is not { } path) return false;
        if (!path.EndsWith($".{ProjectFile.EXTENSION}", StringComparison.OrdinalIgnoreCase)) path += $".{ProjectFile.EXTENSION}";
        return await Write(path);
    }

    private async Task<bool> Write(string path)
    {
        try
        {
            await File.WriteAllTextAsync(path, ProjectFile.Encode(controller.Project));
            controller.Saved(path);
            settings?.RememberProject(path);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            await DialogWindow.Error(owner, "Couldn't save", e.Message);
            return false;
        }
    }

    /// <summary>
    /// Asks which zoom to export at (standard 100% by default, or the zoom on
    /// screen), then where to save the PNG.
    /// </summary>
    public async Task ExportPng(double screenDayWidth)
    {
        if (await ExportOptionsDialog.Ask(owner, screenDayWidth) is not { } dayWidth) return;
        var file = await Storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export chart as PNG",
            SuggestedFileName = $"{PngExport.SafeName(controller.Project.Name)}.png",
            DefaultExtension = "png",
            FileTypeChoices = [PngType],
            ShowOverwritePrompt = true,
        });
        if (file?.TryGetLocalPath() is not { } path) return;
        if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) path += ".png";
        try
        {
            await File.WriteAllBytesAsync(path, PngExport.Render(new GanttLayout(controller.Schedule, dayWidth)));
            notify?.Invoke($"Exported {Path.GetFileName(path)}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            await DialogWindow.Error(owner, "Couldn't export the chart", e.Message);
        }
    }

    /// <summary>True when there are no unsaved edits, or the user chose to discard or save them.</summary>
    public async Task<bool> OkToDiscard()
    {
        if (!controller.IsDirty) return true;
        var choice = await DialogWindow.Choose(owner, "Save changes?", $"\"{controller.Project.Name}\" has unsaved changes.",
            new DialogChoice("Cancel", "cancel"),
            new DialogChoice("Don't save", "discard"),
            new DialogChoice("Save", "save", IsDefault: true));
        return choice switch
        {
            "discard" => true,
            "save" => await Save(),
            _ => false,
        };
    }
}
