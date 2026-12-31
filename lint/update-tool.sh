#!/usr/bin/env bash
# Usage: update-tool.sh <folder with dydo's NuGet packages>
# Does what a user of the last release does: a project is set up with that release from nuget.org, `dotnet tool update`
# brings the packages in the folder, and the hook commands the old release wrote must then reach a guard that works.
set -euo pipefail
# shellcheck source=lint/release-machine.sh
. "$(dirname "$0")/release-machine.sh"
packages="$(cd "$1" && pwd)"
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT
own_home "$scratch"
# The hooks call `dydo` by name.
export PATH="$scratch/tool:$PATH" DOTNET_NOLOGO=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false
mkdir "$scratch/project"

fail() {
  echo "update-tool: $1 on $(uname -sm)" >&2
  exit 1
}

main=("$packages"/dydo.[0-9]*.nupkg)
{ [ ${#main[@]} = 1 ] && [ -e "${main[0]}" ]; } || fail "$packages holds no one package dydo.<version>.nupkg"
new="$(basename "${main[0]}" .nupkg)"
new="${new#dydo.}"

installed() { dotnet tool list --tool-path "$scratch/tool" | tr -d '\r' | awk '$1 == "dydo" { print $2 }'; }

# The commands each host would run before a shell call: they reach the dydo installed here, in version $1, and it answers one call
# it lets through and one it refuses exactly as the host needs it.
hooks_work() {
  local settings hook program found version answer event='{"session_id":"update-tool","hook_event_name":"PreToolUse","tool_name":"Bash","tool_input":{"command":"COMMAND"}}'
  for settings in .claude/settings.json .codex/hooks.json; do
    hook="$(jq -r '.hooks.PreToolUse[]? | select(.matcher | split("|") | index("Bash")) | .hooks[].command' "$settings" | tr -d '\r')"
    [ -n "$hook" ] || fail "$settings of dydo $old names no hook command"
    program="${hook%% *}"
    found="$(bash -c 'command -v "$0"' "$program" || true)"
    [ "${found%.exe}" = "$scratch/tool/dydo" ] || fail "with dydo $1, '$hook' runs '$found', not the dydo that was installed for this check"
    version="$(bash -c '"$0" version' "$program" | tr -d '\r' || true)"
    [ "$version" = "dydo version $1" ] || fail "with dydo $1, '$hook' runs a program that says '$version'"
    if ! answer="$(echo "${event/COMMAND/git status}" | bash -c "$hook")" || [ -n "$answer" ]; then
      fail "with dydo $1, '$hook' does not let git status through"
    fi
    if ! answer="$(echo "${event/COMMAND/rm -rf \/}" | bash -c "$hook")" || ! is_refusal <<< "$answer"; then
      fail "with dydo $1, '$hook' does not refuse rm -rf / in the form the hosts take. It said '$answer'"
    fi
    echo "update-tool: with dydo $1, '$hook' lets git status through and refuses rm -rf /"
  done
}

# The newest release below the one in the folder, which nuget.org may already list when a stopped release runs again.
curl -fsS --retry 3 https://api.nuget.org/v3-flatcontainer/dydo/index.json > "$scratch/index.json" ||
  fail "nuget.org did not deliver its list of dydo's versions, so nothing was checked; run this again"
jq -er '.versions[]' "$scratch/index.json" | tr -d '\r' > "$scratch/published" ||
  fail "nuget.org's list of dydo's versions cannot be read, so nothing was checked; run this again"
old="$({ sed '/-/d' "$scratch/published"; echo "$new"; } | sort -Vu | awk -v new="$new" '$0 == new { old = last } { last = $0 } END { print old }')"
[ -n "$old" ] || fail "nuget.org has no dydo below $new to update from"

dotnet tool install dydo --tool-path "$scratch/tool" --version "$old" --source https://api.nuget.org/v3/index.json ||
  fail "dydo $old could not be installed from nuget.org, so nothing was checked; run this again"
cd "$scratch/project"
git init -q
# With a shell it does not know, dydo adds its completion to no profile.
SHELL=none dydo init all >/dev/null
hooks_work "$old"

dotnet tool update dydo --tool-path "$scratch/tool" --source "$packages"
[ "$(installed)" = "$new" ] || fail "the update from $old to $new left dydo $(installed)"
hooks_work "$new"
profiles_untouched || fail "a shell profile outside this check's own folder was changed"
