#!/usr/bin/env bash
# Proves gherkin-text-consumers.sh in throwaway Git repositories, one per paper case of DYD-1613:
# a text-only consumer, a runner-executed file, a second runner alongside a text consumer, and a
# change to the consumer alone. Run from anywhere: bash tools/gherkin-text-consumers-check.sh.
# Exits 0 when every case holds.
set -euo pipefail
script="$(cd "$(dirname "$0")" && pwd)/gherkin-text-consumers.sh"
root=$(mktemp -d)
trap 'rm -rf "$root"' EXIT
failures=0
work=''

fresh() { # fresh <name>: a repository whose base branch holds one plain file
  work="$root/$1"
  mkdir -p "$work/tools"
  git -C "$work" init -q -b base
  git -C "$work" config user.email check@example.invalid
  git -C "$work" config user.name check
  cp "$script" "$work/tools/gherkin-text-consumers.sh"
  echo base > "$work/README.txt"
}

put() { # put <path> <content>
  mkdir -p "$(dirname "$work/$1")"
  printf '%s\n' "$2" > "$work/$1"
}

commit() { git -C "$work" add -A; git -C "$work" commit -q -m "$1"; }

expect() { # expect <exit code> <output pattern> <case name>
  local status=0 output
  output=$(cd "$work" && bash tools/gherkin-text-consumers.sh base 2>&1) || status=$?
  if [ "$status" -eq "$1" ] && printf '%s\n' "$output" | grep -q -- "$2" \
    && ! printf '%s\n' "$output" | grep -qiE '(^|[^-])\bexecuted\b'; then
    echo "ok: $3"
  else
    echo "FAIL: $3 (exit $status)"
    printf '%s\n' "$output"
    failures=$((failures + 1))
  fi
}

feature='Feature: Checkout
  Scenario: Pay
    Given a cart
    Then it is paid'

fresh text-only
commit base
git -C "$work" switch -q -c change
put features/pay.feature "$feature"
put test/pay.test.js "const spec = readFileSync('features/pay.feature', 'utf8');"
expect 1 '^text-only: features/pay.feature (read as text at test/pay.test.js:1); no execution route found' \
  'a feature read only as text is flagged'

fresh runner
commit base
git -C "$work" switch -q -c change
put features/pay.feature "$feature"
put steps/pay.steps.js "const spec = loadFeature('features/pay.feature');"
expect 0 '^unknown: features/pay.feature (route at steps/pay.steps.js:1)' \
  'a runner-loaded feature leaves execution unknown and is never called executed'

fresh second-runner
commit base
git -C "$work" switch -q -c change
put features/pay.feature "$feature"
put test/pay.test.js "const spec = readFileSync('features/pay.feature', 'utf8');"
put cucumber.js "module.exports = { default: { paths: ['features/**/*.feature'] } };"
expect 0 '^unknown: features/pay.feature (route at cucumber.js:1)' \
  'a second runner alongside a text consumer leaves execution unknown'

fresh convention
commit base
git -C "$work" switch -q -c change
put Tests/Features/pay.feature "$feature"
put Tests/PayTests.cs 'var spec = File.ReadAllText("Features/pay.feature");'
put Tests/Tests.csproj '<PackageReference Include="Reqnroll.xUnit" Version="2.0.0" />'
put Other/Other.csproj '<PackageReference Include="Reqnroll.xUnit" Version="2.0.0" />'
expect 0 '^unknown: Tests/Features/pay.feature (route at Tests/Tests.csproj:1)' \
  'a runner that discovers by convention leaves execution unknown for features below it'

fresh consumer-only
put features/pay.feature "$feature"
put test/pay.test.js "const spec = readFileSync('features/pay.feature');"
commit base
git -C "$work" switch -q -c change
put test/pay.test.js "const spec = readFileSync('features/pay.feature', 'utf8');"
commit change
expect 1 '^text-only: features/pay.feature (read as text at test/pay.test.js:1)' \
  'a change to the consumer alone brings its unchanged feature into scope'

fresh untouched
put features/pay.feature "$feature"
put test/pay.test.js "const spec = readFileSync('features/pay.feature', 'utf8');"
commit base
git -C "$work" switch -q -c change
put src/other.js "export const other = 1;"
expect 0 '): 0 feature files in scope$' \
  'a change touching neither the feature nor its consumer reports nothing'

[ "$failures" -eq 0 ] && echo "all cases hold" || exit 1
