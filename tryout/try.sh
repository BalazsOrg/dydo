#!/usr/bin/env bash
# DYD-4871, throwaway. try.sh <packages folder>: a 3.6.0 user updates from a local folder, then uses dydo.
set -u
packages="$(cd "$1" && pwd)"; here="$(cd "$(dirname "$0")" && pwd)"
if command -v cygpath >/dev/null; then packages="$(cygpath -m "$packages")"; fi
work="$(mktemp -d)"; cd "$work" || exit 1
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 HOME="$work/home"; mkdir -p "$HOME"
git config --global user.name t; git config --global user.email t@example.invalid; git config --global init.defaultBranch master
printf '<configuration><packageSources><clear/><add key="only" value="%s"/></packageSources></configuration>\n' "$packages" > nuget.config
failed=0
echo "## $(uname -sm), $(ldd --version 2>&1 | head -1), SDK $(dotnet --version)"
dotnet --list-runtimes | grep NETCore.App
[ "${FROM360:-1}" = 1 ] && { dotnet tool install dydo --version 3.6.0 --tool-path old >/dev/null || failed=1; dotnet tool install dydo --version 3.6.0 --tool-path t >/dev/null; }
dotnet tool update dydo --tool-path t || { echo 'UPDATE FAILED'; failed=1; }
ls -la t | tail -n +4; readlink t/dydo || { echo "NOT THE NATIVE PROGRAM"; failed=1; }
ls t/.store/dydo/*/
export PATH="$work/t:$PATH"
dydo version; code=$?
if [ "$code" != 0 ]; then
  echo "## dydo exits $code; falling back to dydo.any"
  printf '{}' | dydo guard; echo "the hook would see exit $?"
  dotnet tool uninstall dydo --tool-path t; dotnet tool install dydo.any --tool-path t; dydo version || failed=1
fi
mkdir p; cd p || exit 1; git init -q; echo '# x' > README.md
dydo init all > ../init.log 2>&1; echo "init exit $?, $(git ls-files -o | wc -l) files"
dydo check > ../check.log 2>&1; echo "check exit $?: $(grep . ../check.log | tail -1)"
call() { printf '{"session_id":"s","cwd":"%s","hook_event_name":"PreToolUse","tool_name":"Bash","tool_input":{"command":"%s"}}' "$(pwd -W 2>/dev/null || pwd)" "$1" | dydo guard --host claude 2>/dev/null; }
call 'rm -rf /' | grep -q '"deny"' && echo "guard refuses rm -rf /" || { echo "GUARD DID NOT REFUSE"; failed=1; }
[ -z "$(call 'git status --short')" ] && echo "guard allows git status" || { echo "GUARD REFUSED git status"; failed=1; }
tls() { LINEAR_API_KEY=none DYDO_LINEAR_ENDPOINT="$1" dydo survey 00000000-0000-4000-8000-000000000000 2>&1 | head -2 | cut -c1-160; }
echo "TLS, good certificate: $(tls https://example.com/)"
echo "TLS, expired certificate: $(tls https://expired.badssl.com/)"
python="$(command -v python3 || command -v python)"
if [ -d ../old ] && [ -n "$python" ]; then "$python" "$here/time.py" ../old/dydo ../t/dydo; fi
exit "$failed"
