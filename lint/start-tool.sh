#!/usr/bin/env bash
# Usage: start-tool.sh <folder with dydo's NuGet packages> [<release archive for this machine>]
# Starts what is about to be published, from the very files, because reading a file cannot prove that it starts:
#   the package `dotnet tool` picks for this machine, the archive, and on Linux the packages that run on the installed .NET.
set -euo pipefail
# shellcheck source=lint/release-machine.sh
. "$(dirname "$0")/release-machine.sh"
root="$(cd "$(dirname "$0")/.." && pwd)"
packages="$(cd "$1" && pwd)"
archive="${2:-}"
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT
# A NuGet cache of the user's could hold another dydo of this version.
own_home "$scratch"

# The guard must refuse, and `init all` and `check` load the libraries that a guard call does not. dydo warns on a .NET it takes
# for an old one, and its network commands refuse there, so it must warn exactly where the .NET is old: <warnings> is 0 or 1.
start() {
  local name="$1" warnings="$2" project
  shift 2
  project="$(mktemp -d "$scratch/project.XXXXXX")"
  if (cd "$project" && git init -q && "$@" version 2> "$project.stderr" &&
    [ "$(grep -c '^WARNING: ' "$project.stderr")" = "$warnings" ] &&
    echo '{"session_id":"start-tool","hook_event_name":"PreToolUse","tool_name":"Bash","tool_input":{"command":"rm -rf /"}}' |
    "$@" guard --host claude | is_refusal &&
    # With a shell it does not know, dydo adds its completion to no profile.
    SHELL=none "$@" init all >/dev/null && "$@" check >/dev/null); then
    echo "start-tool: $name starts, and its guard refuses"
  else
    echo "start-tool: $name does not work on $(uname -sm)" >&2
    exit 1
  fi
}

dotnet tool install dydo --tool-path "$scratch/tool" --source "$packages"
# On Linux and macOS the command must be a link to the native program.
case "$(uname -s)" in Linux | Darwin) readlink "$scratch/tool/dydo" ;; esac
start "the dydo that dotnet tool installs" 0 "$scratch/tool/dydo"

if [ -n "$archive" ]; then
  mkdir "$scratch/archive"
  case "$archive" in
    *.zip) pwsh -NoProfile -Command "Expand-Archive '$archive' '$(cygpath -w "$scratch/archive")'" ;;
    *) tar -xzf "$archive" -C "$scratch/archive" ;;
  esac
  start "$(basename "$archive")" 0 "$scratch/archive/dydo"
fi

if [ "$(uname -s)" = Linux ]; then
  # A .NET that holds the security minimum and nothing else, and one that holds only the oldest .NET 10 here: the pinned SDK
  # brings one without the certificate fix, and the guard must work there too (DYD-4953).
  minimum="$(sed -n 's|.*<RuntimeFrameworkVersion>\(.*\)</RuntimeFrameworkVersion>.*|\1|p' "$root/DynaDocs.csproj")"
  oldest="$(cd "$DOTNET_ROOT/shared/Microsoft.NETCore.App" && printf '%s\n' 10.0.* | sort -V | head -1)"
  [ "$oldest" != "$minimum" ] || { echo "start-tool: no .NET 10 older than $minimum to start on" >&2; exit 1; }
  for version in "$minimum" "$oldest"; do
    mkdir -p "$scratch/dotnet-$version/shared/Microsoft.NETCore.App"
    cp "$DOTNET_ROOT/dotnet" "$scratch/dotnet-$version/"
    ln -s "$DOTNET_ROOT/host" "$scratch/dotnet-$version/host"
    ln -s "$DOTNET_ROOT/shared/Microsoft.NETCore.App/$version" "$scratch/dotnet-$version/shared/Microsoft.NETCore.App/$version"
  done
  for platform in any linux-musl-x64 linux-musl-arm64; do
    unzip -q "$packages/dydo.$platform".[0-9]*.nupkg 'tools/*' -d "$scratch/$platform"
    program="$scratch/$platform/tools/net10.0/$platform/dydo.dll"
    # dydo promises to start on every .NET 10. The starts below cannot show that for one older than the oldest here.
    tr -d ' \r\n' < "${program%.dll}.runtimeconfig.json" |
      grep -F '"rollForward":"LatestMinor","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}' >/dev/null ||
      { echo "start-tool: dydo.$platform does not ask .NET for 10.0.0 or any later 10.x, so it would not start on every .NET 10" >&2; exit 1; }
    start "dydo.$platform on .NET $minimum" 0 "$scratch/dotnet-$minimum/dotnet" "$program"
    start "dydo.$platform on .NET $oldest" 1 "$scratch/dotnet-$oldest/dotnet" "$program"
  done
fi
profiles_untouched || { echo "start-tool: a shell profile outside this check's own folder was changed" >&2; exit 1; }
