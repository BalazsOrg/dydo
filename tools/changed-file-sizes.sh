#!/usr/bin/env bash
# The changed-file size check (T13, T15, T16) until dydo's own changed-file gate ships: every file the
# branch adds or changes against its base, tests and docs included, stays at or under 20,000 bytes
# (5k tokens, counted as bytes / 4). A suite test cannot see the merge base reliably, so this runs as
# a gate command, from the repository root:
#
#   bash tools/changed-file-sizes.sh [base]    # base defaults to origin/feature/dydo-4-0-0
#
# It covers committed changes since the merge base, uncommitted ones and untracked files, prints the
# five largest, and exits 1 naming every file over the limit. Files nobody writes by hand are listed
# in changed-file-sizes.ignore beside this script (DR 069, path a): each entry is one exact path from
# the repository root, under its own `#` reason line, and is skipped. An entry without a reason, or
# one that matches no file, fails the check. tools/changed-file-sizes-check.sh proves this.
set -euo pipefail
base=${1:-origin/feature/dydo-4-0-0}
limit=20000
ignore="$(dirname "$0")/changed-file-sizes.ignore"
ignored=()
if [ -f "$ignore" ]; then
  reason=''
  while IFS= read -r line || [ -n "$line" ]; do
    case "$line" in
      '') reason='' ;;
      '#'*) reason=$line ;;
      *)
        if [ -z "$reason" ]; then echo "ignore entry without a reason line: $line" >&2; exit 1; fi
        if [ ! -f "$line" ]; then echo "ignore entry matches no file: $line" >&2; exit 1; fi
        ignored+=("$line")
        reason='' ;;
    esac
  done < "$ignore"
fi
fork=$(git merge-base "$base" HEAD)
changed=()
skipped=()
while IFS= read -r -d '' file; do
  listed=''
  for entry in "${ignored[@]}"; do [ "$file" = "$entry" ] && listed=1; done
  if [ -n "$listed" ]; then skipped+=("$file"); else changed+=("$file"); fi
done < <( { git diff --name-only --diff-filter=AMRC -z "$fork"; git ls-files --others --exclude-standard -z; } | sort -zu)
sizes=''
if [ "${#changed[@]}" -gt 0 ]; then
  sizes=$(printf '%s\0' "${changed[@]}" | xargs -0 -r wc -c | grep -v ' total$' | sort -rn || true)
fi
count=$(printf '%s\n' "$sizes" | grep -c . || true)
echo "changed or new files against $base (merge base ${fork:0:8}): $count"
if [ "${#skipped[@]}" -gt 0 ]; then
  echo "skipped by $ignore:"
  printf ' %s\n' "${skipped[@]}"
fi
echo "five largest:"
printf '%s\n' "$sizes" | head -n 5
over=$(printf '%s\n' "$sizes" | awk -v limit="$limit" '$1 > limit')
if [ -n "$over" ]; then
  echo "over $limit bytes:"
  printf '%s\n' "$over"
  exit 1
fi
echo "all at or under $limit bytes"
