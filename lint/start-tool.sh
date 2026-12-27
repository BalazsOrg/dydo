#!/usr/bin/env bash
# Usage: start-tool.sh <folder with dydo's NuGet packages> [<release archive for this machine>]
# Starts what is about to be published, from the very files, because reading a file cannot prove that it starts:
#   the package `dotnet tool` picks for this machine, the archive, and on Linux the packages that run on the installed .NET.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
packages="$(cd "$1" && pwd)"
archive="${2:-}"
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT
# `dydo init` may add its completion to the user's shell profile, and a NuGet cache could hold another dydo of this version.
export HOME="$scratch/home"
mkdir "$HOME"

# The guard must refuse, and `init all` and `check` load the libraries that a guard call does not.
start() {
  local name="$1" project
  shift
  project="$(mktemp -d "$scratch/project.XXXXXX")"
  if (cd "$project" && git init -q && "$@" version &&
    echo '{"session_id":"start-tool","hook_event_name":"PreToolUse","tool_name":"Bash","tool_input":{"command":"rm -rf /"}}' |
    "$@" guard --host claude | grep '"permissionDecision":"deny"' >/dev/null &&
    "$@" init all >/dev/null && "$@" check >/dev/null); then
    echo "start-tool: $name starts, and its guard refuses"
  else
    echo "start-tool: $name does not work on $(uname -sm)" >&2
    exit 1
  fi
}

dotnet tool install dydo --tool-path "$scratch/tool" --source "$packages"
# On Linux and macOS the command must be a link to the native program.
case "$(uname -s)" in Linux | Darwin) readlink "$scratch/tool/dydo" ;; esac
start "the dydo that dotnet tool installs" "$scratch/tool/dydo"

if [ -n "$archive" ]; then
  mkdir "$scratch/archive"
  case "$archive" in
    *.zip) pwsh -NoProfile -Command "Expand-Archive '$archive' '$(cygpath -w "$scratch/archive")'" ;;
    *) tar -xzf "$archive" -C "$scratch/archive" ;;
  esac
  start "$(basename "$archive")" "$scratch/archive/dydo"
fi

if [ "$(uname -s)" = Linux ]; then
  # A .NET that holds the documented minimum and nothing else, so that a package asking for any other runtime fails.
  minimum="$(sed -n 's|.*<RuntimeFrameworkVersion>\(.*\)</RuntimeFrameworkVersion>.*|\1|p' "$root/DynaDocs.csproj")"
  mkdir -p "$scratch/dotnet/shared/Microsoft.NETCore.App"
  cp "$DOTNET_ROOT/dotnet" "$scratch/dotnet/"
  ln -s "$DOTNET_ROOT/host" "$scratch/dotnet/host"
  ln -s "$DOTNET_ROOT/shared/Microsoft.NETCore.App/$minimum" "$scratch/dotnet/shared/Microsoft.NETCore.App/$minimum"
  for platform in any linux-musl-x64 linux-musl-arm64; do
    unzip -q "$packages/dydo.$platform".[0-9]*.nupkg 'tools/*' -d "$scratch/$platform"
    start "dydo.$platform on .NET $minimum" "$scratch/dotnet/dotnet" --roll-forward Disable "$scratch/$platform/tools/net10.0/$platform/dydo.dll"
  done
fi
