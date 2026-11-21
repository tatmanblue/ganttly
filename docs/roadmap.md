# Roadmap

## Done (v0.1, 2026-11-21: the C# / Avalonia port)

Everything in the Flutter version's v0.1 ([matt-raffel-eb/ganttly](https://github.com/matt-raffel-eb/ganttly)), ported:

- Scheduling engine: working days, holidays, finish-to-start links with lag, summaries, milestones, pinned starts, deadline, link problems reported. Tested against hand-worked dates, including a holiday week.
- Task grid editing: name, status, days, start (pin/unpin), predecessors; add, delete, indent, outdent, move; undo/redo; keyboard shortcuts.
- Live Gantt chart: bars that skip non-working days, summary brackets, milestones, link arrows, today line, deadline column, zoom, selection shared with the grid.
- Save / Save As / Open (`.ganttly` JSON, the same format as the Flutter version), unsaved-changes prompt on New and Open.
- PNG export of the whole chart with a title and task table; asks for the zoom: Standard (100%, default) or as on screen.
- Chart scrolling both ways with always-visible scrollbars; zoom (buttons, ⌘/Ctrl + wheel around the pointer, Fit, 100%).
- Resizable grid columns and grid/chart divider, remembered between launches.
- The sample project is a bundled `.ganttly` file, loaded like any project.
- Reopens the last project opened or saved; the sample on a first start.

New in this version:

- **Ask before closing with unsaved changes** (the window's close button): item 1 of the Flutter version's "Next", which Avalonia supports directly (`Window.Closing`).
- Escape in a grid cell puts its value back; an edit in progress is committed before Save, Undo or Export.
- Builds for any platform from any OS (`scripts/build.sh`), as self-contained executables.

## Next

1. **macOS app bundle** (`Ganttly.app` with an icon and `Info.plist`), signing and notarisation; an installer or package for Windows and Linux.
2. **An app icon** (the Flutter version still has Flutter's default).
3. **A recent-files list** (File menu or a toolbar drop-down).
4. **Drag in the chart:** move a bar to pin its start, drag its end to change the duration, drag from one bar to another to link them.
5. **Collapse and expand summaries** in the grid and chart.
6. **Notes and % complete** in the grid (the model and file already have them).
7. **Platform menus** (File, Edit, View) with the same shortcuts: Avalonia's `NativeMenu` gives macOS a real menu bar.
8. **Dark theme** (the chart's colours are made for white today).

## Later

- Critical path highlighting and slack.
- More link types (start-to-start, finish-to-finish).
- MS Project XML (MSPDI) import and export.
- Baselines: save a snapshot and show drift against it.
- Resources and resource levelling.
- Printing / PDF export.
- A virtualised grid if projects grow to thousands of rows (today every row is a control).
