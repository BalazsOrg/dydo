#!/usr/bin/env bash
set -euo pipefail
export LC_ALL=C

fail() {
  echo "check-packages: $1" >&2
  exit 1
}

entries() {
  case "$1" in
    *.nupkg) unzip -Z1 "$1" | grep -v -E '^(_rels/|\[Content_Types\]\.xml$|package/services/metadata/)' | sort ;;
    *.tgz) tar -tzf "$1" | sort ;;
  esac
}

expect_entries() {
  local package="$1" expected="$2" actual
  actual="$(entries "$package")"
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
  nuspec="$(unzip -p "$1" Dydo.Analyzers.nuspec)"
  grep -q '<developmentDependency>true</developmentDependency>' <<<"$nuspec" || fail "$1 is not a development dependency"
  if grep -q '<dependency ' <<<"$nuspec"; then fail "$1 declares a package dependency"; fi
}

check_tool() {
  if unzip -p "$1" dydo.nuspec | grep -q -i 'Dydo.Analyzers'; then fail "$1 names Dydo.Analyzers"; fi
  if entries "$1" | grep -q -i 'Dydo.Analyzers'; then fail "$1 carries Dydo.Analyzers"; fi
}

check_plugin() {
  local actual base
  actual="$(entries "$1")"
  for base in LICENSE README.md index.d.mts index.mjs package.json plugin.mjs; do
    grep -q -x "package/$base" <<<"$actual" || fail "$1 lacks $base"
  done
  if grep -v -x -E 'package/(LICENSE|README\.md|index\.d\.mts|index\.mjs|package\.json|plugin\.mjs|rules/[^/]+\.mjs)' <<<"$actual"; then
    fail "$1 carries files outside the plugin"
  fi
}

[ "$#" -gt 0 ] || fail "usage: check-packages.sh <package file>..."
for package in "$@"; do
  [ -f "$package" ] || fail "$package does not exist"
  case "$(basename "$package")" in
    Dydo.Analyzers.*.nupkg) check_analyzers "$package" ;;
    dydo.*.nupkg) check_tool "$package" ;;
    eslint-plugin-dydo-*.tgz) check_plugin "$package" ;;
    *) fail "$package is not a dydo package" ;;
  esac
  echo "check-packages: $package passed"
done
