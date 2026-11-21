# Ganttly app (.NET / Avalonia)

The .NET solution. See the [project README](../README.md) for how to run it and [docs/architecture.md](../docs/architecture.md) for how the code is organised.

```sh
dotnet build                               # everything (warnings are errors)
dotnet run --project Ganttly.App           # the app
dotnet test                                # all tests
dotnet test --project Ganttly.Core.Tests   # one test project
```

| Project | What it is |
|---|---|
| `Ganttly.Core` | Model, scheduling engine, file format, editing state. No UI. |
| `Ganttly.App` | The Avalonia desktop app. |
| `Ganttly.Core.Tests` | xUnit tests for the core. |
| `Ganttly.App.Tests` | UI tests on Avalonia's headless platform. |

Package versions are in `Directory.Packages.props`, shared build settings in `Directory.Build.props`, and the SDK and test runner in `global.json`.
