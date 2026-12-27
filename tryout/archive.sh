#!/usr/bin/env bash
# DYD-4871, throwaway. archive.sh <release archive>: unpacked and used the way someone without .NET uses it.
set -u
archive="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"
work="$(mktemp -d)"; cd "$work" || exit 1
export HOME="$work/home"; mkdir -p "$HOME" bin
git config --global user.name t; git config --global user.email t@example.invalid; git config --global init.defaultBranch master
failed=0
echo "## archive $(basename "$archive") on $(uname -m), $(ldd --version 2>&1 | head -1)"
tar -xzf "$archive" -C bin; ls bin
export PATH="$work/bin:/usr/bin:/bin"; unset DOTNET_ROOT
dydo version || { echo "DOES NOT START"; exit 1; }
mkdir p; cd p || exit 1; git init -q; echo '# x' > README.md
dydo init all > ../init.log 2>&1; echo "init exit $?, $(git ls-files -o | wc -l) files"
dydo check > ../check.log 2>&1; echo "check exit $?: $(grep . ../check.log | tail -1)"
call() { printf '{"session_id":"s","cwd":"%s","hook_event_name":"PreToolUse","tool_name":"Bash","tool_input":{"command":"%s"}}' "$(pwd)" "$1" | dydo guard --host claude 2>/dev/null; }
call 'rm -rf /' | grep -q '"deny"' && echo "guard refuses rm -rf /" || { echo "GUARD DID NOT REFUSE"; failed=1; }
[ -z "$(call 'git status --short')" ] && echo "guard allows git status" || { echo "GUARD REFUSED git status"; failed=1; }
tls() { LINEAR_API_KEY=none DYDO_LINEAR_ENDPOINT="$1" dydo survey 00000000-0000-4000-8000-000000000000 2>&1 | head -2 | cut -c1-160; }
echo "TLS, good certificate: $(tls https://example.com/)"
echo "TLS, expired certificate: $(tls https://expired.badssl.com/)"
exit "$failed"
