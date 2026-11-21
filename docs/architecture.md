# Architecture

One rule shapes the app: **the project is the single source of truth, and everything on screen is computed from it.** The grid and the chart are two views of the same data, so they can't disagree.

```
 user edit ──► ProjectController ──► Project (immutable) ──► Scheduler.Compute() ──► Schedule
                   │  undo/redo                                                       │
                   └──────────── Changed event ──► grid + chart + summary ◄───────────┘
```

This is a C# port of the Flutter app ([matt-raffel-eb/ganttly](https://github.com/matt-raffel-eb/ganttly)). The layers, names and behaviour follow it closely, so a change in one is easy to carry to the other.

## Projects (`src/`)

| Project / folder | Role | Depends on |
|---|---|---|
| `Ganttly.Core/Model` | `Project`, `ProjectTask`, `Dependency`, `WorkStatus`: what the user entered. Immutable records (edits use `with`); dates are `DateOnly`, so time zones never move a task. `SampleProject` loads the start-up example, a `.ganttly` file embedded in the assembly (`Samples/`). | nothing |
| `Ganttly.Core/Engine` | `WorkCalendar` (working-day maths, like Excel's WORKDAY/NETWORKDAYS) and `Scheduler.Compute()` (every task's start and finish). | `Model` |
| `Ganttly.Core/IO` | `ProjectFile`: the `.ganttly` JSON format, versioned (System.Text.Json). `AppSettings`: a small `settings.json` per user (the last project, reopened on start-up by `Startup`; the grid's widths). | `Model` |
| `Ganttly.Core/State` | `ProjectController`: the open project, the computed schedule, selection, undo/redo (whole-project snapshots, up to 200), unsaved-changes flag, and the edit operations (add, delete, indent, move…). Raises `Changed` after each. `DependencyText` and `DayText` read and write what the grid shows. | `Model`, `Engine` |
| `Ganttly.App` | The window (`Views/MainWindow.cs`), the task grid (`Grid/`), the chart and PNG export (`Gantt/`), dialogs (`Dialogs/`), file actions. | all of the above, Avalonia |

`Ganttly.Core` has no UI dependency at all, which is what the Flutter version's "pure Dart" engine was: it can be tested, reused (a CLI, a server) or put behind a different UI.

## Why Avalonia

The original was Flutter. For C#, the options were:

- **.NET MAUI:** no Linux desktop support, so it fails the Windows + macOS + Linux requirement (and its macOS support is Mac Catalyst).
- **Avalonia (chosen):** one codebase for Windows, macOS and Linux; mature desktop support; it draws every pixel itself through Skia, like Flutter. That last point matters most here: the Gantt chart is custom drawing (`Control.Render(DrawingContext)`, the equivalent of Flutter's `CustomPainter`), and the same drawing code can render into a `RenderTargetBitmap` for the PNG export, exactly as the original shares its painters between screen and export.
- **Uno Platform:** also cross-platform, but heavier (WinUI API surface) for a single-window desktop tool.

## Scheduling rules (`Engine/Scheduler.cs`)

- Finish-to-start links only, with an optional lag in working days (negative overlaps).
- A leaf task starts on the first working day allowed by the project start, its own pinned start ("start no earlier than"), every summary above it, and its predecessors. It lasts its duration in working days.
- A milestone (duration 0) after other work sits on that work's last day, and its successors start the next working day. A free-standing milestone marks the start of its day.
- A summary spans the tasks under it. Its own links and pinned start hold back every task under it.
- Circular, self and unknown links are reported on the task (red outline, an icon in the grid, a count in the summary bar) and otherwise ignored, so one bad link never blanks the chart.

The whole schedule is recomputed after every edit. That's simple and plenty fast for hundreds of tasks; make it incremental only if profiling says so.

## The window

The window is built in C# rather than XAML: its layout depends on measured sizes (the grid's width, the chart's minimum) and its rows follow the project, so code is the clearer place for it. `App.axaml` holds the theme (Fluent, light, compact) and the few styles: toolbar buttons and the borderless grid cells.

After every `Changed`, `MainWindow.Refresh()` redraws the toolbar state, the summary bar, the grid rows and the chart from the controller. Grid rows (`Grid/TaskGridRow.cs`) belong to a task id and are updated in place rather than rebuilt, so the cell you are typing in keeps its focus while the rest of the plan moves. A cell (`Grid/EditCell.cs`, a styled `TextBox`) commits on Enter or when focus leaves; if the text is rejected it flashes red and goes back. Shortcuts that save, undo or export first commit a cell being edited.

## The chart

`Gantt/GanttLayout.cs` holds the sizes, date range and zoom; `Gantt/GanttRenderer.cs` draws the date header and the rows onto any `DrawingContext`. The screen (`Gantt/GanttViews.cs`) and the PNG export (`Gantt/PngExport.cs`) use the same renderer, so the export always matches what you see. The export draws the full chart, not just the visible part, plus a title and a task table, into a `RenderTargetBitmap` at 2× and encodes it as PNG.

On screen, the date header is pinned and drawn with the rows' horizontal scroll offset. The rows sit in a `ScrollViewer` that scrolls both ways, with both scrollbars always shown. The grid and the chart scroll up and down together (each `ScrollChanged` sets the other's offset). A tunnelling wheel handler does what the scroll viewer doesn't: ⌘/Ctrl + wheel zooms around the pointer, and the wheel over the header (or with Shift) scrolls sideways. Zoom is the width of a day in pixels (22 = 100%, 4 to 64).

The task grid's column widths (`Grid/GridColumns.cs`) and the grid's width (set with the divider; null means as wide as its columns) are window state in `MainWindow`, like the zoom, and are saved in `settings.json` after each drag or reset. They never go in the project file. The chart always keeps at least 200 px, so a column can't grow past that and, in a narrow window, the grid scrolls sideways.

## Packages

Kept few, with versions in one place (`src/Directory.Packages.props`):

- **Avalonia** (+ Desktop, Fluent theme, Inter font): the UI. Inter is bundled so the chart and the export look the same on every system.
- **Material.Icons.Avalonia:** the toolbar and grid icons (the same Material icons as the original).
- **AvaloniaUI.DiagnosticsSupport:** developer tools (F12), debug builds only.
- Tests: **xUnit v3** on Microsoft.Testing.Platform (enabled in `src/global.json`), and **Avalonia.Headless.XUnit**. The UI tests pin xUnit v3 3.x because Avalonia's headless runner is built against it.

Build settings shared by every project are in `src/Directory.Build.props`: `net11.0`, nullable on, the recommended .NET analyzers, and warnings as errors.

## Code style

Beyond the usual C# conventions (and the analyzers, which treat warnings as errors):

- Private and protected fields have no `_` prefix: `gridScroll`, not `_gridScroll`. Where a parameter has the same name as a field, the field is written `this.name` (typically in constructors: `this.settings = settings`).
- No single-character member names (fields, properties, methods, constants). Method parameters and locals may be short (`Color c`, `var d`).
- Constants (`const`, at class level or in a method) are UPPER_SNAKE_CASE: `GanttLayout.ROW_HEIGHT`, `MIN_CHART_WIDTH`. `static readonly` values keep PascalCase. Analyzer rule CA1707 (no underscores in names) is off for this reason.
- Each enum is in its own file (`WorkStatus.cs`, `GridColumn.cs`).
- Classes use regular constructors rather than primary constructors; records keep their positional form.

## Tests

- `Ganttly.Core.Tests`: the calendar, the scheduler (hand-worked dates, the sample plan, a holiday week), statuses, the controller's edits and undo, the file format, start-up and settings.
- `Ganttly.App.Tests`: the real window on Avalonia's headless platform with Skia drawing: editing cells, the status menu, shortcuts, zoom and scrolling, column and divider resizing (by simulated mouse drags), the export options, the PNG itself and the chart's pixels.
- `ScreenshotTests` writes `docs/images/sample.png` and `sample-export.png`; it runs only when `GANTTLY_SCREENSHOTS` names a folder: `GANTTLY_SCREENSHOTS=$PWD/docs/images scripts/test.sh Ganttly.App.Tests --filter-class Ganttly.App.Tests.ScreenshotTests`.

## Platform notes

- Settings (the last project, the grid's column widths and width) live in `~/Library/Application Support/Ganttly/settings.json` (macOS), `%APPDATA%\Ganttly` (Windows) or `$XDG_CONFIG_HOME/ganttly`, default `~/.config/ganttly` (Linux): the same places as the Flutter version, so the two share them.
- Window: 1440 × 860 by default.
- `scripts/build.sh` publishes a self-contained single-file executable per platform. It isn't signed or notarised, and on macOS it isn't wrapped in an `.app` bundle yet.
- Linux needs the usual X11/Wayland desktop libraries plus fontconfig; the Inter font is bundled.
