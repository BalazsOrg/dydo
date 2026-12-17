#!/usr/bin/env bash
# The changed-file Gherkin text-consumer check (DYD-1613): reports Gherkin .feature files that the
# repository demonstrably consumes only as text, and leaves execution unknown wherever it cannot
# be ruled out. It never reports a file as executed. Run from the repository root:
#
#   bash tools/gherkin-text-consumers.sh [base]    # base defaults to origin/feature/dydo-4-0-0
#
# In scope: every .feature file the branch adds or changes against the merge base (committed,
# uncommitted or untracked), and every .feature file whose name appears in a changed non-feature
# file, so a change to the consumer alone brings its unchanged feature in.
#
# Each scoped feature is then judged from the files around it (Markdown and the .feature files
# themselves are never consumers):
#   - a line naming the file that also reads text (read...(, open(, Get-Content, ...) is text use;
#   - any other line naming the file is a possible execution route;
#   - any line holding a *.feature glob is a possible route for every feature;
#   - a file naming a Gherkin runner (Cucumber, Reqnroll, behave, ...) in its path or content is a
#     possible route for every feature at or below its directory, because runners discover by
#     convention.
# A feature with text use and no possible route prints `text-only` and fails the check. Anything
# else prints `unknown` with the first route found, or "no consumer found". A route is evidence
# that execution is possible, not that it happens. tools/gherkin-text-consumers-check.sh proves this.
set -euo pipefail
base=${1:-origin/feature/dydo-4-0-0}
fork=$(git merge-base "$base" HEAD)
self=':!tools/gherkin-text-consumers*.sh'
runners='cucumber|reqnroll|specflow|behave|pytest-bdd|pytest_bdd|godog|gauge|karate|lightbdd|xbehave|playwright-bdd'
reads='(^|[^A-Za-z0-9_])[Rr]ead[A-Za-z_]*[[:space:]]*\(|(^|[^A-Za-z0-9_])open[[:space:]]*\(|Get-Content|read_text'

mapfile -d '' changed < <( { git diff --name-only --diff-filter=AMRC -z "$fork"; git ls-files --others --exclude-standard -z; } | sort -zu)
mapfile -t features < <( { git ls-files -- '*.feature'; git ls-files --others --exclude-standard -- '*.feature'; } | sort -u)

scoped=()
for feature in "${features[@]}"; do
  [ -f "$feature" ] || continue
  name=${feature##*/}
  for file in "${changed[@]}"; do
    [ -f "$file" ] || continue
    if [ "$file" = "$feature" ] || { [[ "$file" != *.feature && "$file" != *.md ]] && grep -qF -- "$name" "$file"; }; then
      scoped+=("$feature")
      break
    fi
  done
done

consumers() { git grep --untracked -n -I "$@" -- ':!*.feature' ':!*.md' "$self" || true; }
globs=$(consumers -E -e '\*\.feature')
runner_lines=$( { consumers -i -w -E -e "$runners"
  git ls-files --cached --others --exclude-standard -- ':!*.feature' ':!*.md' "$self" \
    | grep -i -w -E -e "$runners" | sed 's/$/:0:(runner by name)/' || true; } )

echo "gherkin text consumers against $base (merge base ${fork:0:8}): ${#scoped[@]} feature files in scope"
flagged=0
for feature in "${scoped[@]}"; do
  name=${feature##*/}
  text='' route=''
  while IFS= read -r line; do
    [ -n "$line" ] || continue
    content=${line#*:*:}
    if printf '%s\n' "$content" | grep -qE -e "$reads"; then
      [ -n "$text" ] || text=${line%:"$content"}
    else
      [ -n "$route" ] || route=${line%:"$content"}
    fi
  done < <(consumers -F -e "$name")
  [ -n "$route" ] || route=$(printf '%s\n' "$globs" | grep -m1 . | cut -d: -f1,2 || true)
  if [ -z "$route" ]; then
    while IFS= read -r line; do
      [ -n "$line" ] || continue
      file=${line%%:*}
      dir=$(dirname "$file")
      if [ "$dir" = . ] || [[ "$feature" == "$dir"/* ]]; then route=$(printf '%s\n' "$line" | cut -d: -f1,2); break; fi
    done <<< "$runner_lines"
  fi
  if [ -n "$route" ]; then
    echo "unknown: $feature (route at $route)"
  elif [ -n "$text" ]; then
    echo "text-only: $feature (read as text at $text); no execution route found"
    flagged=$((flagged + 1))
  else
    echo "unknown: $feature (no consumer found)"
  fi
done
if [ "$flagged" -gt 0 ]; then
  echo "$flagged feature files read only as text: run their steps under a runner, or move the cases into the executable test"
  exit 1
fi
