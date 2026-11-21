#!/usr/bin/env bash
# Runs Ganttly from source (debug build; F12 opens Avalonia's developer tools).
source "$(dirname "$0")/_common.sh"

dotnet run --project "$APP" -- "$@"
