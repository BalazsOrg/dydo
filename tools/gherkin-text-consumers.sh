#!/usr/bin/env bash
# The changed-file Gherkin text-read report (DYD-1613). A heuristic, not a verifier: it lists lines
# that look like a read of a Gherkin .feature file as text, as `possible text read (heuristic, not
# verified)`. Line matching cannot parse code, so it has false positives (a call in a trailing
# comment or a string) and misses (built paths, multi-line calls; an absolute path is also resolved
# against the consumer's directory, DYD-3305). It never decides execution: no inventory of execution
# routes is complete (a runner may be started from CI, by convention, or by another tool), so every
# feature ends `execution unknown`. Informational. Run from the repository root:
#
#   bash tools/gherkin-text-consumers.sh [base]    # base defaults to origin/feature/dydo-4-0-0
#
# In scope: every .feature file the branch adds or changes against the merge base (committed,
# uncommitted or untracked), and every .feature file named on a line of a changed non-feature file,
# so a change to the consumer alone brings its unchanged feature in.
#
# A line is listed as a possible read of feature F only when it is no comment (//, /*, *, # leader) and a read call
# (read...(, Read...(, open() takes as its whole first argument one string literal that resolves to
# F and to no other feature, relative to the repository root or to the reading file's directory.
# That literal must close the call, or be followed only by an encoding (read...) or a read-only
# mode ('r', 'rt', 'rb'). Any other line naming F's file name is `unattributed`, unless one of its
# literals resolves to a different single feature. Markdown and .feature files are never consumers.
#
# Exit 0 after a full report. Exit 2 with `scan incomplete: <reason>` when a listing, sort, search
# or path resolution fails, a changed file cannot be read, or a path holds a newline: an
# incomplete scan is never reported as clean.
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
nl=$'\n'
while IFS= read -r -d '' file; do
  [[ "$file" != *"$nl"* ]] || incomplete 'a changed path holds a newline'
  [ -e "$file" ] || continue
  [ -r "$file" ] || incomplete "cannot read changed file $file"
  changed[$file]=1
done < "$tmp/changed"
while IFS= read -r -d '' file; do
  [[ "$file" != *"$nl"* ]] || incomplete 'a feature path holds a newline'
  [ -f "$file" ] && feature[$file]=1
done < "$tmp/features"

resolve() { # resolve <reading file> <literal>: prints each existing feature the literal names
  local dir path seen=''
  dir=$(dirname -- "$1") || return 2
  for path in "$2" "$dir/$2"; do
    path=$(realpath -m --relative-to=. -- "$path") || return 2
    if [ -n "${feature[$path]:-}" ] && [ "$path" != "$seen" ]; then printf '%s\n' "$path"; seen=$path; fi
  done
}
# A read: read...( or open( whose first argument is one whole string literal, closed at once or
# followed only by an encoding (read...) or a read-only mode (both). Matched case-insensitively.
s='[[:space:]]*'
q="('[^'\"]+'|\"[^'\"]+\")"
enc="utf-?8|utf-?16|ascii|latin-?1"
mode="('r[tb]?'|\"r[tb]?\")"
kw="encoding${s}=${s}${q}"
read_call="(^|[^a-z0-9_])read[a-z_]*${s}\(${s}${q}${s}(\)|,${s}('($enc)'|\"($enc)\"|encoding\.[a-z0-9]+|$mode|$kw)${s}\))"
open_call="(^|[^a-z0-9_])open${s}\(${s}${q}${s}(\)|,${s}($mode|$kw)${s}\))"
read_literals() { # prints the literal each read on the line takes
  local out
  out=$(grep -oiE -e "$read_call" -e "$open_call" <<< "$1") || [ $? -eq 1 ] || return 2
  [ -z "$out" ] || sed -E "s/^[^'\"]*\\(${s}['\"]([^'\"]+)['\"].*\$/\\1/" <<< "$out"
}
literals() { # prints every quoted literal on the line
  local out
  out=$(grep -oE "[\"'][^\"']+[\"']" <<< "$1") || [ $? -eq 1 ] || return 2
  [ -z "$out" ] || sed 's/^.//; s/.$//' <<< "$out"
}
comment() { # a line led by //, /*, * or #
  local text=${1#"${1%%[![:space:]]*}"}
  [[ "$text" == //* || "$text" == '/*'* || "$text" == '*'* || "$text" == '#'* ]]
}
features_named() { # features_named <reading file> <literal>: sets hits to the features it names
  local out
  out=$(resolve "$1" "$2") || incomplete "resolving $2 in $1 failed"
  hits=()
  [ -z "$out" ] || mapfile -t hits <<< "$out"
}

report=() scoped=0 names=()
if [ "${#feature[@]}" -gt 0 ]; then
  printf '%s\0' "${!feature[@]}" | sort -z > "$tmp/names" || incomplete 'sorting feature paths failed'
  mapfile -d '' names < "$tmp/names"
fi
for f in "${names[@]}"; do
  name=${f##*/}
  git grep --untracked -z -n -I -F -e "$name" -- ':!*.feature' ':!*.md' > "$tmp/hits"
  status=$?
  [ "$status" -le 1 ] || incomplete "searching for $name failed"
  reads=() unattributed=() in_scope=${changed[$f]:-}
  while IFS= read -r -d '' file && IFS= read -r -d '' line && IFS= read -r content; do
    [[ "$file" != *"$nl"* ]] || incomplete 'a consumer path holds a newline'
    site="$file:$line"
    is_read='' other='' names_f=''
    if ! comment "$content"; then
      lits=$(read_literals "$content") || incomplete "matching reads in $site failed"
      while IFS= read -r lit; do
        [ -n "$lit" ] || continue
        features_named "$file" "$lit"
        [ "${#hits[@]}" -eq 1 ] && [ "${hits[0]}" = "$f" ] && is_read=1
      done <<< "$lits"
    fi
    if [ -z "$is_read" ]; then
      lits=$(literals "$content") || incomplete "reading literals in $site failed"
      while IFS= read -r lit; do
        [[ "$lit" == "$name" || "$lit" == */"$name" ]] || continue
        features_named "$file" "$lit"
        for hit in "${hits[@]}"; do [ "$hit" = "$f" ] && names_f=1; done
        [ "${#hits[@]}" -eq 1 ] && [ "${hits[0]}" != "$f" ] && other=1
      done <<< "$lits"
      [ -n "$other" ] && [ -z "$names_f" ] && continue
    fi
    if [ -n "$is_read" ]; then reads+=("$site"); else unattributed+=("$site"); fi
    [ -n "${changed[$file]:-}" ] && in_scope=1
  done < "$tmp/hits"
  [ -n "$in_scope" ] || continue
  scoped=$((scoped + 1))
  report+=("$f: execution unknown")
  for site in "${reads[@]}"; do report+=("  possible text read (heuristic, not verified): $site"); done
  for site in "${unattributed[@]}"; do report+=("  unattributed mention: $site"); done
  [ "${#reads[@]}" -gt 0 ] || [ "${#unattributed[@]}" -gt 0 ] || report+=('  no possible text read found')
done

echo "gherkin text reads against $base (merge base ${fork:0:8}): $scoped feature files in scope"
echo "heuristic, not verified: line matching cannot parse code, so it has false positives (a read" \
  "call inside a trailing comment or a string) and misses (paths built at run time, multi-line" \
  "calls, absolute paths, which it also resolves against the consumer's directory); execution is" \
  "always unknown"
[ "${#report[@]}" -eq 0 ] || printf '%s\n' "${report[@]}"
exit 0
