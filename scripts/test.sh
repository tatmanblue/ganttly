#!/usr/bin/env bash
# Builds everything (warnings are errors, analyzers on), then runs every test.
#   scripts/test.sh                                    all tests
#   scripts/test.sh Ganttly.Core.Tests                 one test project
#   scripts/test.sh Ganttly.App.Tests --filter-class Ganttly.App.Tests.GridResizeTests
source "$(dirname "$0")/_common.sh"

cd "$SRC"
dotnet build Ganttly.slnx
if [[ $# -eq 0 ]]; then
  dotnet test --solution Ganttly.slnx --no-build
else
  project="$1"; shift
  dotnet test --project "$project" --no-build -- "$@"
fi
