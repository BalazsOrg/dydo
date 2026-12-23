#!/usr/bin/env bash
# Proves gherkin-text-consumers.sh in throwaway Git repositories: one per paper case of DYD-1613
# (a text-only consumer, a runner-loaded file, a second runner alongside a text consumer, a change
# to the consumer alone) and per counterexample from its reviews (Behave run from CI, same-named
# features, near-miss calls, comments and strings, an accented path, an incomplete scan). The report
# is a heuristic: the cases pin what it lists as a possible read, including known false positives
# and misses, never a verdict. Run from anywhere: bash tools/gherkin-text-consumers-check.sh.
# Exits 0 when every case holds.
set -euo pipefail
script="$(cd "$(dirname "$0")" && pwd)/gherkin-text-consumers.sh"
root=$(mktemp -d)
trap 'rm -rf "$root"' EXIT
failures=0
work=''
possible='  possible text read \(heuristic, not verified\): '
mention='  unattributed mention: '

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

expect() { # expect <exit code> <case name> <absent pattern or ''> <present pattern>...
  local code=$1 name=$2 absent=$3 status=0 output ok=1 pattern
  shift 3
  (cd "$work" && bash tools/gherkin-text-consumers.sh base) > "$root/report" 2> "$root/errors" || status=$?
  output=$(cat "$root/report" "$root/errors")
  [ "$status" -eq "$code" ] || ok=''
  if [ "$code" -eq 2 ] && [ -s "$root/report" ]; then ok=''; fi
  for pattern in "$@"; do printf '%s\n' "$output" | grep -qE -- "$pattern" || ok=''; done
  if [ -n "$absent" ] && printf '%s\n' "$output" | grep -qE -- "$absent"; then ok=''; fi
  # No line may claim a definite read or any execution verdict.
  if printf '%s\n' "$output" | grep -qiE 'text-only|read as text|execution: |not executed|is executed'; then ok=''; fi
  if printf '%s\n' "$output" | grep -E '^[^ ].*\.feature: ' | grep -qvE ': execution unknown$'; then ok=''; fi
  if [ -n "$ok" ]; then
    echo "ok: $name"
  else
    echo "FAIL: $name (exit $status)"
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
expect 0 'a text read is listed as possible, and execution stays unknown' '' \
  '^heuristic, not verified: .*false positives.*misses.*execution is always unknown' \
  '^features/pay\.feature: execution unknown$' "^${possible}test/pay\\.test\\.js:1\$"

fresh runner
branch
put features/pay.feature "$feature"
put steps/pay.steps.js "const spec = loadFeature('features/pay.feature');"
expect 0 'a runner-loaded feature is only a mention' 'possible text read' \
  "^${mention}steps/pay\\.steps\\.js:1\$"

fresh second-runner
branch
put features/pay.feature "$feature"
put test/pay.test.js "$reader"
put cucumber.js "module.exports = { default: { paths: ['features/**/*.feature'] } };"
expect 0 'a second runner alongside a text consumer changes nothing claimed' '' \
  '^features/pay\.feature: execution unknown$' "^${possible}test/pay\\.test\\.js:1\$"

fresh behave-ci
branch
put features/pay.feature "$feature"
put test/pay.test.js "$reader"
put features/steps/pay_steps.py "@given('a cart')"
put ci/run.sh 'behave features'
expect 0 'a feature Behave runs from CI is never declared unexecuted' '' \
  '^features/pay\.feature: execution unknown$' "^${possible}test/pay\\.test\\.js:1\$"

fresh consumer-only
put features/pay.feature "$feature"
put test/pay.test.js "const spec = readFileSync('features/pay.feature');"
branch
put test/pay.test.js "$reader"
commit change
expect 0 'a change to the consumer alone brings its unchanged feature into scope' '' \
  '^features/pay\.feature: execution unknown$' "^${possible}test/pay\\.test\\.js:1\$"

fresh same-name
put a/pay.feature "$feature"
put b/pay.feature "$feature"
put test/pay.test.js "const spec = readFileSync('a/pay.feature');"
branch
put test/pay.test.js "const spec = readFileSync('a/pay.feature', 'utf8');"
commit change
expect 0 'a read of one of two same-named features is listed under that path only' '^b/pay\.feature' \
  '^a/pay\.feature: execution unknown$' "^${possible}test/pay\\.test\\.js:1\$"

fresh relative
branch
put Tests/Features/pay.feature "$feature"
put Features/pay.feature "$feature"
put Tests/PayTests.cs 'var spec = File.ReadAllText("Features/pay.feature");'
expect 0 'a read that resolves to two features is only a mention' 'possible text read' \
  '^Tests/Features/pay\.feature: execution unknown$' "^${mention}Tests/PayTests\\.cs:1\$"

fresh absolute
branch
put features/pay.feature "$feature"
put test.js "readFileSync('/features/pay.feature', 'utf8');"
put inside.js "readFileSync('$work/features/pay.feature', 'utf8');"
put test/relative.js "readFileSync('../features/pay.feature', 'utf8');"
expect 0 'trap DYD-3305: only relative paths can be joined to the consumer directory' "^${possible}test\\.js:1\$" \
  "^${mention}test\\.js:1\$" "^${possible}inside\\.js:1\$" "^${possible}test/relative\\.js:1\$"

fresh other-read
branch
put features/pay.feature "$feature"
put steps/pay.steps.js "readConfig(); loadFeature('features/pay.feature');"
expect 0 'an unrelated read on the same line is only a mention' 'possible text read' \
  "^${mention}steps/pay\\.steps\\.js:1\$"

fresh accented
branch
put 'features/fizetés.feature' "$feature"
put test/pay.test.js "const spec = readFileSync('features/fizetés.feature', 'utf8');"
expect 0 'an accented path survives discovery' '' \
  '^features/fizetés\.feature: execution unknown$' "^${possible}test/pay\\.test\\.js:1\$"

fresh incomplete
put "test/late"$'\n'"consumer.js" "readFileSync('features/refund.feature');"
branch
put features/pay.feature "$feature"
put test/pay.test.js "$reader"
put features/refund.feature "$feature"
expect 2 'trap DYD-3300/3302: a late consumer scan failure withholds the entire report' \
  'execution unknown|feature files in scope' '^scan incomplete: a consumer path holds a newline$'

fresh newline
branch
put "features/new"$'\n'"line/pay.feature" "$feature"
expect 2 'a path holding a newline reports the scan incomplete' 'execution unknown' '^scan incomplete'

beside_read() { # beside_read <repo> <consumer path> <consumer line> <listed as: possible|mention> <case name>
  local site=${2//./\\.}:1 shown=$possible hidden=$mention
  [ "$4" = possible ] || { shown=$mention; hidden=$possible; }
  fresh "$1"
  branch
  put features/pay.feature "$feature"
  put features/pay.feature.bak "$feature"
  put test/pay.test.js "$reader"
  put "$2" "$3"
  expect 0 "$5" "^${hidden}${site}\$" \
    "^${possible}test/pay\\.test\\.js:1\$" "^${shown}${site}\$"
}
beside_read concat test/concat.js "const bak = readFileSync('features/pay.feature' + '.bak', 'utf8');" mention \
  'a literal that is only a prefix of the read argument is only a mention'
beside_read write test/write.py "open('features/pay.feature', 'w')" mention \
  'an open for writing is only a mention'
beside_read append test/append.py "open('features/pay.feature', 'r+')" mention \
  'an open for reading and writing is only a mention'
beside_read slashes test/comment.js "// const spec = readFileSync('features/pay.feature', 'utf8');" mention \
  'a read in a // comment line is only a mention'
beside_read hash test/comment.py "# spec = open('features/pay.feature').read()" mention \
  'a read in a # comment line is only a mention'
beside_read star test/block.js " * readFileSync('features/pay.feature', 'utf8')" mention \
  'a read in a * comment line is only a mention'
beside_read built test/built.js "const spec = readFileSync(path.join(dir, 'pay.feature'), 'utf8');" mention \
  'known miss: a path built at run time is only a mention'
beside_read trailing test/trailing.js "const spec = fixture; // readFileSync('features/pay.feature', 'utf8')" possible \
  'known false positive: a call in a trailing comment is listed as a possible read'
beside_read quoted test/quoted.sh "reader=\"const spec = readFileSync('features/pay.feature', 'utf8');\"" possible \
  'known false positive: a call quoted inside a string is listed as a possible read'

fresh read-forms
branch
put features/pay.feature "$feature"
put test/mode.py "spec = open('features/pay.feature', 'r').read()"
put test/encoding.py "spec = open('features/pay.feature', encoding='utf-8').read()"
put test/Pay.cs 'var spec = File.ReadAllText("features/pay.feature", Encoding.UTF8);'
expect 0 'reads with an encoding or a read mode are listed as possible' '' \
  "^${possible}test/Pay\\.cs:1\$" "^${possible}test/encoding\\.py:1\$" "^${possible}test/mode\\.py:1\$"

fresh untouched
put features/pay.feature "$feature"
put test/pay.test.js "$reader"
branch
put src/other.js "export const other = 1;"
expect 0 'a change touching neither the feature nor its consumer reports nothing' 'pay\.feature' \
  '\): 0 feature files in scope'

[ "$failures" -eq 0 ] && echo "all cases hold" || exit 1
