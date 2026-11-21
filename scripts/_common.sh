# Shared by the scripts in this folder. Not run on its own.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
SRC="$ROOT/src"
APP="$SRC/Ganttly.App"

if ! command -v dotnet >/dev/null 2>&1; then
  echo "The .NET SDK isn't installed. Install .NET 11 (https://dot.net), then try again." >&2
  exit 1
fi

# This machine's desktop platform: macos, linux or windows.
host_platform() {
  case "$(uname -s)" in
    Darwin) echo macos ;;
    Linux) echo linux ;;
    MINGW* | MSYS* | CYGWIN*) echo windows ;;
    *) echo "Unsupported system: $(uname -s)" >&2; exit 1 ;;
  esac
}

# The .NET runtime identifier for a platform on this machine's CPU (x64 or arm64).
runtime_id() {
  local arch
  case "$(uname -m)" in
    arm64 | aarch64) arch=arm64 ;;
    *) arch=x64 ;;
  esac
  case "$1" in
    macos) echo "osx-$arch" ;;
    linux) echo "linux-$arch" ;;
    windows) echo "win-$arch" ;;
    *) echo "Unknown platform: $1 (use macos, windows or linux)" >&2; exit 1 ;;
  esac
}
