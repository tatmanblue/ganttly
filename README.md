# Ganttly

A desktop project planner with a live Gantt chart. You edit tasks in a grid and the chart redraws as you type; you can save and open projects and export the whole chart as a PNG.

Built with C# on .NET 11 and [Avalonia](https://avaloniaui.net) for Windows, macOS and Linux. This is a port of the original Flutter app, [matt-raffel-eb/ganttly](https://github.com/matt-raffel-eb/ganttly); both read and write the same `.ganttly` files.

![The sample project](docs/images/sample.png)

## Repository layout

| Path | What's there |
|---|---|
| `src/` | The .NET solution (`Ganttly.slnx`): the app, its core library and the tests (below) |
| `docs/` | Architecture, file format, roadmap, the original assessment |
| `scripts/` | Run, test, build and clean (below) |

| Project | What it is |
|---|---|
| `src/Ganttly.Core` | The model, the scheduling engine, the `.ganttly` file and the editing state. Plain .NET, no UI. |
| `src/Ganttly.App` | The Avalonia desktop app: the window, the task grid, the chart, PNG export, dialogs. |
| `src/Ganttly.Core.Tests` | Tests for the core (xUnit). |
| `src/Ganttly.App.Tests` | Tests that drive the real window on Avalonia's headless platform, with real (Skia) drawing. |

## Run it

You need the [.NET 11 SDK](https://dot.net) (`src/global.json` pins 11.0.100 or a later 11.0 feature band). The scripts are bash; on Windows run them from Git Bash. Run them from anywhere:

| Script | What it does |
|---|---|
| `scripts/run.sh` | Runs the app from source (debug; F12 opens Avalonia's developer tools). |
| `scripts/test.sh [project] [options]` | Builds everything (warnings are errors), then runs the tests: all, or one test project. |
| `scripts/build.sh [platform]` | A self-contained release build (runs without .NET installed) in `build/<runtime>/`; prints where it is. |
| `scripts/clean.sh` | Deletes build output and restores packages, for a build in a strange state. |

`platform` is `windows`, `macos` or `linux`; it defaults to the machine you're on, for its CPU (x64 or arm64). Unlike the Flutter version, any platform can be built on any OS. The macOS build is a plain executable, not yet an `.app` bundle (see the [roadmap](docs/roadmap.md)).

To use .NET directly: `cd src && dotnet build`, `dotnet test`, or `dotnet run --project Ganttly.App`. Visual Studio, Rider and VS Code (C# Dev Kit) open `src/Ganttly.slnx`.

## Using it

The app reopens the last project you opened or saved. On a first start (or if that file has been moved or deleted) it shows a sample plan, "Website relaunch", an ordinary `.ganttly` file bundled with the app (`src/Ganttly.Core/Samples/`). New starts an empty project.

- **Grid:** click a cell to edit; Enter or clicking away saves it, Escape puts it back. An invalid entry flashes red and goes back.
  - **Status:** click to pick Not started, Started, Done or Cancelled. A cancelled task's name is struck through. A summary's status comes from the tasks under it (cancelled ones left out): Done when all are done, Started when any has started or is done. Status doesn't change the schedule. On the chart, a done task gets a green ✓ after its bar, and a cancelled task is a dashed outline with no fill.
  - **Days:** working days. `0` makes a milestone.
  - **Start:** shows the worked-out start. Typing a date (`11/16`, `2026-11-16`) pins it: the task starts no earlier than that. Clear it to unpin. Pinned starts are shown in blue with a pin.
  - **After:** predecessor task numbers, e.g. `2, 5+3` (after task 2, and 3 working days after task 5).
  - Indent a task under the one above to make that one a summary; its dates then come from the tasks under it.
  - **Column widths:** drag the right edge of a column title to resize it; double-click a title to restore its default width. Drag the line between the grid and the chart to give either more room (the grid then scrolls sideways); double-click it to fit the columns again. The chart always keeps at least 200 px. Widths are remembered between launches.
- **Chart:** bars skip weekends and holidays; summaries are dark brackets; milestones are diamonds; arrows show links; the dotted line is today; the red column is the deadline. A ✓ after a bar means done; a dashed outline means cancelled. Click a row to select it.
  - **Scroll:** up and down with the wheel; sideways with the scrollbar at the bottom, the wheel over the date header, Shift + wheel, or a trackpad swipe.
  - **Zoom:** the toolbar's − / + buttons (the percentage between them resets to 100%), ⌘/Ctrl + scroll wheel over the chart (zooms where the pointer is), or Fit to see the whole plan.
- **Export PNG** (picture icon, ⌘E): the whole chart with a title and task table. It asks which zoom to use: **Standard (100%)**, the default, so every export looks the same, or **As on screen**.
- **Project settings** (sliders icon): name, start date, deadline, holidays.
- **Closing the window** with unsaved changes asks whether to save them first.

Shortcuts (⌘ on macOS, Ctrl elsewhere): N new, O open, S save, ⇧S save as, E export PNG, Z / ⇧Z (or Y) undo / redo, Enter add task below, ] / [ indent / outdent, ⇧↑ / ⇧↓ move, ⌫ delete, = / − zoom, 0 zoom to 100%.

Projects are saved as `.ganttly` files (JSON; see [docs/file-format.md](docs/file-format.md)).

## License

MIT; see [LICENSE](LICENSE).
