#!/usr/bin/env bash
# Deletes build output and restores packages, for when a build gets into a strange state.
source "$(dirname "$0")/_common.sh"

rm -rf "$ROOT/build"
find "$SRC" -type d \( -name bin -o -name obj \) -prune -exec rm -rf {} +
dotnet restore "$SRC/Ganttly.slnx"
