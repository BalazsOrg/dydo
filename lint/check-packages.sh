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
    *.tgz)
      listing="$(tar -tzf "$1")" || fail "$1 is not a readable gzip tarball"
      sort <<<"$listing"
      ;;
  esac
}

manifest() {
  unzip -p "$1" "$2" || fail "$1 has no readable $2"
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
analyzers/dotnet/cs/Dydo.Analyzers.dll
build/Dydo.Analyzers.PublishedSurface.targets
build/Dydo.Analyzers.targets"
  nuspec="$(manifest "$1" Dydo.Analyzers.nuspec)" || exit 1
  grep -q '<developmentDependency>true</developmentDependency>' <<<"$nuspec" || fail "$1 is not a development dependency"
  if grep -q '<dependency ' <<<"$nuspec"; then fail "$1 declares a package dependency"; fi
}

check_tool() {
  local nuspec actual
  nuspec="$(manifest "$1" dydo.nuspec)" || exit 1
  actual="$(entries "$1")" || exit 1
  if grep -q -i 'Dydo.Analyzers' <<<"$nuspec"; then fail "$1 names Dydo.Analyzers"; fi
  if grep -q -i 'Dydo.Analyzers' <<<"$actual"; then fail "$1 carries Dydo.Analyzers"; fi
}

check_plugin() {
  local actual base manifest
  actual="$(entries "$1")" || exit 1
  for base in LICENSE README.md index.d.mts index.mjs package.json plugin.mjs; do
    grep -q -x "package/$base" <<<"$actual" || fail "$1 lacks $base"
  done
  if grep -v -x -E 'package/(LICENSE|README\.md|index\.d\.mts|index\.mjs|package\.json|plugin\.mjs|(lib|rules)/[^/]+\.mjs)' <<<"$actual"; then
    fail "$1 carries files outside the plugin"
  fi
  manifest="$(tar -xzOf "$1" package/package.json)" || fail "$1 has no readable package.json"
  if grep -q -E '"(dependencies|bundleDependencies|bundledDependencies)"' <<<"$manifest"; then
    fail "$1 declares a dependency it would ship"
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
