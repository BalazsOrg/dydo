#!/usr/bin/env bash
# The changed-file Gherkin text-read report (DYD-1613). It lists where the repository demonstrably
# reads a Gherkin .feature file as text. It never decides execution: no inventory of execution
# routes is complete (a runner may be started from CI, by convention, or by another tool), so every
# feature ends `execution unknown`. Informational. Run from the repository root:
#
#   bash tools/gherkin-text-consumers.sh [base]    # base defaults to origin/feature/dydo-4-0-0
#
# In scope: every .feature file the branch adds or changes against the merge base (committed,
# uncommitted or untracked), and every .feature file named on a line of a changed non-feature file,
# so a change to the consumer alone brings its unchanged feature in.
#
# A line is a read of feature F only when the quoted literal passed straight to a read call
# (read...(, Read...(, open() resolves to F and to no other feature, relative to the repository
# root or to the reading file's directory. Any other line naming F's file name is `unattributed`,
# unless one of its literals resolves to a different single feature. Markdown and .feature files
# are never consumers. Paths stay NUL-delimited, so any file name survives.
#
# Exit 0 after a full report. Exit 2 with `scan incomplete: <reason>` when a listing or search
# fails or a changed file cannot be read: an incomplete scan is never reported as clean.
# tools/gherkin-text-consumers-check.sh proves this.
set -uo pipefail
base=${1:-origin/feature/dydo-4-0-0}
incomplete() { echo "scan incomplete: $1" >&2; exit 2; }
top=$(git rev-parse --show-toplevel) || incomplete 'not inside a Git work tree'
cd "$top" || incomplete "cannot enter $top"
fork=$(git merge-base "$base" HEAD) || incomplete "no merge base with $base"
tmp=$(mktemp -d) || incomplete 'no temporary directory'
trap 'rm -rf "$tmp"' EXIT

git diff --name-only --diff-filter=AMRC -z "$fork" > "$tmp/changed" || incomplete 'git diff failed'
git ls-files --others --exclude-standard -z >> "$tmp/changed" || incomplete 'listing untracked files failed'
git ls-files --cached --others --exclude-standard -z -- '*.feature' > "$tmp/features" \
  || incomplete 'listing feature files failed'
declare -A changed=() feature=()
while IFS= read -r -d '' file; do
  [ -e "$file" ] || continue
  [ -r "$file" ] || incomplete "cannot read changed file $file"
  changed[$file]=1
done < "$tmp/changed"
while IFS= read -r -d '' file; do [ -f "$file" ] && feature[$file]=1; done < "$tmp/features"

resolve() { # resolve <reading file> <literal>: prints each existing feature the literal names
  local dir path seen=''
  dir=$(dirname -- "$1")
  for path in "$2" "$dir/$2"; do
    path=$(realpath -m --relative-to=. -- "$path")
    [ -n "${feature[$path]:-}" ] && [ "$path" != "$seen" ] && { printf '%s\n' "$path"; seen=$path; }
  done
}
literals() { grep -oE "[\"'][^\"']+[\"']" <<< "$1" | sed 's/^.//; s/.$//'; }
read_literals() {
  grep -oE "(^|[^A-Za-z0-9_])([Rr]ead[A-Za-z_]*|open)[[:space:]]*\([[:space:]]*[\"'][^\"']+[\"']" <<< "$1" \
    | grep -oE "[\"'][^\"']+[\"']$" | sed 's/^.//; s/.$//'
}

join() { local out=$1; shift; for site in "$@"; do out+=", $site"; done; printf '%s' "$out"; }

report=() scoped=0
mapfile -t names < <(for f in "${!feature[@]}"; do printf '%s\n' "$f"; done | sort)
for f in "${names[@]}"; do
  name=${f##*/}
  git grep --untracked -z -n -I -F -e "$name" -- ':!*.feature' ':!*.md' > "$tmp/hits"
  status=$?
  [ "$status" -le 1 ] || incomplete "searching for $name failed"
  reads=() unattributed=() in_scope=${changed[$f]:-}
  while IFS= read -r -d '' file && IFS= read -r -d '' line && IFS= read -r content; do
    site="$file:$line"
    is_read='' other='' names_f=''
    while IFS= read -r lit; do
      [ -n "$lit" ] || continue
      mapfile -t hits < <(resolve "$file" "$lit")
      [ "${#hits[@]}" -eq 1 ] && [ "${hits[0]}" = "$f" ] && is_read=1
    done < <(read_literals "$content")
    if [ -z "$is_read" ]; then
      while IFS= read -r lit; do
        [[ "$lit" == "$name" || "$lit" == */"$name" ]] || continue
        mapfile -t hits < <(resolve "$file" "$lit")
        if [ "${#hits[@]}" -eq 1 ] && [ "${hits[0]}" != "$f" ]; then other=1
        elif printf '%s\n' "${hits[@]}" | grep -qxF -- "$f"; then names_f=1; fi
      done < <(literals "$content")
      [ -n "$other" ] && [ -z "$names_f" ] && continue
    fi
    if [ -n "$is_read" ]; then reads+=("$site"); else unattributed+=("$site"); fi
    [ -n "${changed[$file]:-}" ] && in_scope=1
  done < "$tmp/hits"
  [ -n "$in_scope" ] || continue
  scoped=$((scoped + 1))
  entry="$f:"
  [ "${#reads[@]}" -gt 0 ] && entry+=" read as text at $(join "${reads[@]}");"
  [ "${#unattributed[@]}" -gt 0 ] && entry+=" unattributed at $(join "${unattributed[@]}");"
  [ "${#reads[@]}" -gt 0 ] || [ "${#unattributed[@]}" -gt 0 ] || entry+=" no read found;"
  report+=("$entry execution unknown")
done

echo "gherkin text reads against $base (merge base ${fork:0:8}): $scoped feature files in scope"
[ "${#report[@]}" -eq 0 ] || printf '%s\n' "${report[@]}"
exit 0
