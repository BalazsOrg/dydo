#!/usr/bin/env bash
# Proves gherkin-text-consumers.sh in throwaway Git repositories: one per paper case of DYD-1613
# (a text-only consumer, a runner-loaded file, a second runner alongside a text consumer, a change
# to the consumer alone) and per counterexample from its review (Behave run from CI, two features
# with the same name, a mention beside an unrelated read, an accented path, an incomplete scan).
# Run from anywhere: bash tools/gherkin-text-consumers-check.sh. Exits 0 when every case holds.
set -euo pipefail
script="$(cd "$(dirname "$0")" && pwd)/gherkin-text-consumers.sh"
root=$(mktemp -d)
trap 'chmod -R u+rwx "$root"; rm -rf "$root"' EXIT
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
branch() { commit base; git -C "$work" switch -q -c change; }

expect() { # expect <exit code> <present pattern> <case name> [<absent pattern>]
  local status=0 output ok=1
  output=$(cd "$work" && bash tools/gherkin-text-consumers.sh base 2>&1) || status=$?
  [ "$status" -eq "$1" ] || ok=''
  printf '%s\n' "$output" | grep -qE -- "$2" || ok=''
  if [ -n "${4:-}" ] && printf '%s\n' "$output" | grep -qE -- "$4"; then ok=''; fi
  if printf '%s\n' "$output" | grep -qiE 'text-only|execution: (yes|established)|not executed'; then ok=''; fi
  if [ -n "$ok" ]; then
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
reader="const spec = readFileSync('features/pay.feature', 'utf8');"

fresh text-only
branch
put features/pay.feature "$feature"
put test/pay.test.js "$reader"
expect 0 '^features/pay\.feature: read as text at test/pay\.test\.js:1; execution unknown$' \
  'a text read is reported, and execution stays unknown'

fresh runner
branch
put features/pay.feature "$feature"
put steps/pay.steps.js "const spec = loadFeature('features/pay.feature');"
expect 0 '^features/pay\.feature: unattributed at steps/pay\.steps\.js:1; execution unknown$' \
  'a runner-loaded feature is no read, and execution stays unknown' 'read as text'

fresh second-runner
branch
put features/pay.feature "$feature"
put test/pay.test.js "$reader"
put cucumber.js "module.exports = { default: { paths: ['features/**/*.feature'] } };"
expect 0 '^features/pay\.feature: read as text at test/pay\.test\.js:1; execution unknown$' \
  'a second runner alongside a text consumer changes nothing claimed'

fresh behave-ci
branch
put features/pay.feature "$feature"
put test/pay.test.js "$reader"
put features/steps/pay_steps.py "@given('a cart')"
put ci/run.sh 'behave features'
expect 0 '^features/pay\.feature: read as text at test/pay\.test\.js:1; execution unknown$' \
  'a feature Behave runs from CI is never declared unexecuted'

fresh consumer-only
put features/pay.feature "$feature"
put test/pay.test.js "const spec = readFileSync('features/pay.feature');"
branch
put test/pay.test.js "$reader"
commit change
expect 0 '^features/pay\.feature: read as text at test/pay\.test\.js:1; execution unknown$' \
  'a change to the consumer alone brings its unchanged feature into scope'

fresh same-name
put a/pay.feature "$feature"
put b/pay.feature "$feature"
put test/pay.test.js "const spec = readFileSync('a/pay.feature');"
branch
put test/pay.test.js "const spec = readFileSync('a/pay.feature', 'utf8');"
commit change
expect 0 '^a/pay\.feature: read as text at test/pay\.test\.js:1; execution unknown$' \
  'a read of one of two same-named features is attributed to that path only' '^b/pay\.feature: read'

fresh relative
branch
put Tests/Features/pay.feature "$feature"
put Features/pay.feature "$feature"
put Tests/PayTests.cs 'var spec = File.ReadAllText("Features/pay.feature");'
expect 0 '^Tests/Features/pay\.feature: unattributed at Tests/PayTests\.cs:1; execution unknown$' \
  'a read that resolves to two features is left unknown' 'read as text'

fresh other-read
branch
put features/pay.feature "$feature"
put steps/pay.steps.js "readConfig(); loadFeature('features/pay.feature');"
expect 0 '^features/pay\.feature: unattributed at steps/pay\.steps\.js:1; execution unknown$' \
  'an unrelated read on the same line is not attributed to the feature' 'read as text'

fresh accented
branch
put 'features/fizetés.feature' "$feature"
put test/pay.test.js "const spec = readFileSync('features/fizetés.feature', 'utf8');"
expect 0 '^features/fizetés\.feature: read as text at test/pay\.test\.js:1; execution unknown$' \
  'an accented path survives discovery'

fresh incomplete
branch
put features/pay.feature "$feature"
put test/pay.test.js "$reader"
chmod 000 "$work/test/pay.test.js"
expect 2 '^scan incomplete' 'an unreadable changed file reports the scan incomplete, not clean' 'execution unknown'
chmod 644 "$work/test/pay.test.js"

fresh untouched
put features/pay.feature "$feature"
put test/pay.test.js "$reader"
branch
put src/other.js "export const other = 1;"
expect 0 '\): 0 feature files in scope' \
  'a change touching neither the feature nor its consumer reports nothing' 'pay\.feature'

[ "$failures" -eq 0 ] && echo "all cases hold" || exit 1
