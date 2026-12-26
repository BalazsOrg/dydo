#!/usr/bin/env bash
# Proves the ignore file of changed-file-sizes.sh in a throwaway Git repository: a listed oversized
# file passes, an unlisted one still fails, and an entry without a reason or matching no file fails.
# Run from anywhere: bash tools/changed-file-sizes-check.sh. Exits 0 when every case holds.
set -euo pipefail
script="$(cd "$(dirname "$0")" && pwd)/changed-file-sizes.sh"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
git -C "$work" init -q -b base
git -C "$work" config user.email check@example.invalid
git -C "$work" config user.name check
mkdir "$work/tools"
cp "$script" "$work/tools/changed-file-sizes.sh"
echo small > "$work/small.txt"
git -C "$work" add -A
git -C "$work" commit -q -m base
git -C "$work" switch -q -c change
head -c 20001 /dev/zero | tr '\0' a > "$work/vendored.txt"
failures=0

expect() { # expect <exit code> <output pattern> <case name>
  local status=0 output
  output=$(cd "$work" && bash tools/changed-file-sizes.sh base 2>&1) || status=$?
  if [ "$status" -eq "$1" ] && printf '%s\n' "$output" | grep -q -- "$2"; then
    echo "ok: $3"
  else
    echo "FAIL: $3 (exit $status)"
    printf '%s\n' "$output"
    failures=$((failures + 1))
  fi
}

printf '# vendored, written by nobody here\nvendored.txt\n' > "$work/tools/changed-file-sizes.ignore"
expect 0 'all at or under' 'a listed oversized file passes'

head -c 20001 /dev/zero | tr '\0' b > "$work/authored.txt"
expect 1 'authored.txt' 'an unlisted oversized file still fails'
rm "$work/authored.txt"

printf '# vendored\nvendored.txt\n\n# gone\nmissing.txt\n' > "$work/tools/changed-file-sizes.ignore"
expect 1 'matches no file: missing.txt' 'an entry that matches no file fails'

printf 'vendored.txt\n' > "$work/tools/changed-file-sizes.ignore"
expect 1 'without a reason line: vendored.txt' 'an entry without a reason fails'

[ "$failures" -eq 0 ] && echo "all cases hold" || exit 1
