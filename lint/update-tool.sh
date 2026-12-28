#!/usr/bin/env bash
# Usage: update-tool.sh <folder with dydo's NuGet packages>
# Does what a user of the last release does: a project is set up with that release from nuget.org, `dotnet tool update`
# brings the packages in the folder, and the hook commands the old release wrote must then reach a guard that works.
set -euo pipefail
packages="$(cd "$1" && pwd)"
new="$(basename "$packages"/dydo.[0-9]*.nupkg .nupkg)"
new="${new#dydo.}"
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT
# `dydo init` may add its completion to the user's shell profile. The hooks call `dydo` by name, so it has to come from here.
export HOME="$scratch/home" PATH="$scratch/tool:$PATH" DOTNET_NOLOGO=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false
mkdir "$HOME" "$scratch/project"

fail() {
  echo "update-tool: $1 on $(uname -sm)" >&2
  exit 1
}

installed() { dotnet tool list --tool-path "$scratch/tool" | tr -d '\r' | awk '$1 == "dydo" { print $2 }'; }

# The commands each host would run before a shell call, asked with one call the guard lets through and one it refuses.
hooks_work() {
  local settings hook answer event='{"session_id":"update-tool","hook_event_name":"PreToolUse","tool_name":"Bash","tool_input":{"command":"COMMAND"}}'
  for settings in .claude/settings.json .codex/hooks.json; do
    hook="$(jq -r '.hooks.PreToolUse[]? | select(.matcher | split("|") | index("Bash")) | .hooks[].command' "$settings" | tr -d '\r')"
    [ -n "$hook" ] || fail "$settings of dydo $old names no hook command"
    if ! answer="$(echo "${event/COMMAND/git status}" | bash -c "$hook")" || [ -n "$answer" ]; then
      fail "with dydo $1, '$hook' does not let git status through"
    fi
    echo "${event/COMMAND/rm -rf \/}" | bash -c "$hook" | grep '"permissionDecision":"deny"' >/dev/null ||
      fail "with dydo $1, '$hook' does not refuse rm -rf /"
    echo "update-tool: with dydo $1, '$hook' lets git status through and refuses rm -rf /"
  done
}

# The newest release below the one in the folder, which nuget.org may already list when a stopped release runs again.
old="$({ curl -fsS https://api.nuget.org/v3-flatcontainer/dydo/index.json | jq -r '.versions[]' | tr -d '\r' | grep -v -- -; echo "$new"; } |
  sort -Vu | grep -B1 -Fx "$new" | head -n 1)"
[ "$old" != "$new" ] || fail "nuget.org has no dydo below $new to update from"

dotnet tool install dydo --tool-path "$scratch/tool" --version "$old" --source https://api.nuget.org/v3/index.json
cd "$scratch/project"
git init -q
dydo init all >/dev/null
hooks_work "$old"

dotnet tool update dydo --tool-path "$scratch/tool" --source "$packages"
[ "$(installed)" = "$new" ] || fail "the update from $old to $new left dydo $(installed)"
hooks_work "$new"
