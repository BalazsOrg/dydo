#!/usr/bin/env bash
# Usage: start-tool.sh <folder with dydo's NuGet packages>
# Installs dydo from the folder alone, as `dotnet tool` does for this machine, and has its guard refuse a call. On Linux and
# macOS the installed command must be the native program.
set -euo pipefail
packages="$1"
tool="$(mktemp -d)"
dotnet tool install dydo --tool-path "$tool" --source "$packages"
case "$(uname -s)" in Linux | Darwin) readlink "$tool/dydo" ;; esac
"$tool/dydo" version
echo '{"session_id":"start-tool","hook_event_name":"PreToolUse","tool_name":"Bash","tool_input":{"command":"rm -rf /"}}' |
  "$tool/dydo" guard --host claude | grep '"permissionDecision":"deny"'
