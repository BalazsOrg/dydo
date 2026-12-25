#!/usr/bin/env bash
set -euo pipefail
export LC_ALL=C

fail() {
  echo "check-packages: $1" >&2
  exit 1
}

entries() {
  local listing
  case "$1" in
    *.nupkg)
      listing="$(unzip -Z1 "$1")" || fail "$1 is not a readable zip archive"
      { grep -v -E '^(_rels/|\[Content_Types\]\.xml$|package/services/metadata/)' <<<"$listing" || true; } | sort
      ;;
    *.zip)
      unzip -Z1 "$1" | tr '\\' '/' || fail "$1 is not a readable zip archive"
      ;;
    *.tar.gz)
      listing="$(tar -tzf "$1")" || fail "$1 is not a readable gzip tarball"
      sed 's|^\./||' <<<"$listing"
      ;;
    *.tgz)
      listing="$(tar -tzf "$1")" || fail "$1 is not a readable gzip tarball"
      grep -v -x -E 'package/rules/[^/]+\.mjs' <<<"$listing" | sort || fail "$1 lacks required plugin files"
      ;;
  esac
}

manifest() {
  case "$1" in
    *.tar.gz) tar -xzOf "$1" "./$2" || fail "$1 has no readable $2" ;;
    *) unzip -p "$1" "$2" || fail "$1 has no readable $2" ;;
  esac
}

# dydo's licence and every third-party notice, word for word as in this checkout, and .NET's own notices. Those name
# the code dydo takes along through .NET: zlib-ng and libunwind in the runtime, xxHash in System.IO.Hashing.
expect_notices() {
  local package="$1" held="$2" root path part text
  root="$(cd "$(dirname "$0")/.." && pwd)"
  for path in LICENSE $(cd "$root" && echo third-party-notices/*.md) third-party-notices/dotnet-third-party-notices.txt; do
    grep -q -x -F -- "$path" <<<"$held" || fail "$package lacks $path"
    if [ -f "$root/$path" ]; then
      cmp -s <(tr -d '\r' < "$root/$path") <(manifest "$package" "$path" | tr -d '\r') || fail "$package holds another $path"
    else
      text="$(manifest "$package" "$path" | tr -d '\r')"
      for part in zlib-ng 'libunwind based code' xxHash; do
        grep -q -x -F "License notice for $part" <<<"$text" || fail "$package holds no notice for $part in $path"
      done
    fi
  done
}

expect_entries() {
  local package="$1" expected="$2" actual
  actual="$(entries "$package")" || exit 1
  [ "$actual" = "$expected" ] || fail "$package holds:
$actual
expected:
$expected"
}

check_analyzers() {
  local nuspec
  expect_entries "$1" "Dydo.Analyzers.nuspec
README.md
analyzers/dotnet/cs/Dydo.Analyzers.dll"
  nuspec="$(manifest "$1" Dydo.Analyzers.nuspec)" || exit 1
  grep -q '<developmentDependency>true</developmentDependency>' <<<"$nuspec" || fail "$1 is not a development dependency"
  if grep -q '<dependency ' <<<"$nuspec"; then fail "$1 declares a package dependency"; fi
}

# The program has the viewer inside. Its script starts with elkjs's copyright headers, which minifying would drop.
# grep reads to the end (-c, not -q): leaving early would break the pipe and fail a good package.
expect_viewer_headers() {
  local package="$1" program="$2" year
  for year in 2017 2021; do
    manifest "$package" "$program" | grep -a -c -F "Copyright (c) $year Kiel University and others" >/dev/null ||
      fail "$package holds a viewer without elkjs's copyright header of $year"
  done
}

check_tool() {
  local nuspec actual program
  nuspec="$(manifest "$1" dydo.nuspec)" || exit 1
  actual="$(entries "$1")" || exit 1
  if grep -q -i 'Dydo.Analyzers' <<<"$nuspec"; then fail "$1 names Dydo.Analyzers"; fi
  if grep -q -i 'Dydo.Analyzers' <<<"$actual"; then fail "$1 carries Dydo.Analyzers"; fi
  expect_notices "$1" "$actual"
  program="$(grep -x -E 'tools/[^/]+/any/dydo\.dll' <<<"$actual")" || fail "$1 holds no dydo program"
  expect_viewer_headers "$1" "$program"
}

check_archive() {
  local actual program
  actual="$(entries "$1")" || exit 1
  program="$(grep -x -E 'dydo(\.exe)?' <<<"$actual")" || fail "$1 holds no dydo program"
  expect_notices "$1" "$actual"
  expect_viewer_headers "$1" "$program"
}

check_plugin() {
  expect_entries "$1" "package/LICENSE
package/README.md
package/bin/dydo-check-structure.mjs
package/bin/dydo-check-test-placement.mjs
package/index.d.mts
package/index.mjs
package/package.json
package/plugin.mjs"
}

[ "$#" -gt 0 ] || fail "usage: check-packages.sh <package or release archive>..."
for package in "$@"; do
  [ -f "$package" ] || fail "$package does not exist"
  case "$(basename "$package")" in
    Dydo.Analyzers.*.nupkg) check_analyzers "$package" ;;
    dydo.*.nupkg) check_tool "$package" ;;
    eslint-plugin-dydo-*.tgz) check_plugin "$package" ;;
    dydo-*.tar.gz | dydo-*.zip) check_archive "$package" ;;
    *) fail "$package is not a dydo package" ;;
  esac
  echo "check-packages: $package passed"
done
