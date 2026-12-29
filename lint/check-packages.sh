#!/usr/bin/env bash
# What a start on the release's machines cannot show. That each package and archive starts, lint/start-tool.sh proves.
set -euo pipefail
export LC_ALL=C
root="$(cd "$(dirname "$0")/.." && pwd)"
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT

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
      grep -v -x -E 'package/(lib|rules)/[^/]+\.mjs' <<<"$listing" | sort || fail "$1 lacks required plugin files"
      ;;
  esac
}

manifest() {
  case "$1" in
    *.tar.gz) tar -xzOf "$1" "./$2" || fail "$1 has no readable $2" ;;
    *) unzip -p "$1" "$2" || fail "$1 has no readable $2" ;;
  esac
}

# dydo's licence and every third-party notice, word for word as in this checkout, and .NET's own notices: the runtime's
# where the runtime is compiled in, else System.IO.Hashing's. dotnet-notices.sha256 has the sum of each, without carriage
# returns, from THIRD-PARTY-NOTICES.TXT in the package it names. A new .NET version may need a new sum: read the new text first.
expect_notices() {
  local package="$1" held="$2" source="$3" path sum
  for path in LICENSE $(cd "$root" && echo third-party-notices/*.md) third-party-notices/dotnet-third-party-notices.txt; do
    grep -q -x -F -- "$path" <<<"$held" || fail "$package lacks $path"
    if [ -f "$root/$path" ]; then
      cmp -s <(tr -d '\r' < "$root/$path") <(manifest "$package" "$path" | tr -d '\r') || fail "$package holds another $path"
    else
      sum="$(manifest "$package" "$path" | tr -d '\r' | sha256sum | cut -d' ' -f1)"
      grep -q "^$sum $source " "$root/lint/dotnet-notices.sha256" || fail "$package holds in $path not the $source text that lint/dotnet-notices.sha256 names"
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
analyzers/dotnet/cs/Dydo.Analyzers.dll
build/Dydo.Analyzers.PublishedSurface.targets
build/Dydo.Analyzers.targets"
  nuspec="$(manifest "$1" Dydo.Analyzers.nuspec)" || exit 1
  grep -q '<developmentDependency>true</developmentDependency>' <<<"$nuspec" || fail "$1 is not a development dependency"
  if grep -q '<dependency ' <<<"$nuspec"; then fail "$1 declares a package dependency"; fi
}

# The program has the viewer inside. Its script starts with elkjs's copyright headers, which minifying would drop.
expect_viewer_headers() {
  local year
  manifest "$1" "$2" > "$scratch/program"
  for year in 2017 2021; do
    grep -a -q -F "Copyright (c) $year Kiel University and others" "$scratch/program" || fail "$1 holds a viewer without elkjs's copyright header of $year"
  done
}

# A Linux program needs the glibc it was linked against, and .NET 10 supports Linux from 2.27 on. The release's machines have a
# later one, so a start there does not show it.
expect_old_glibc() {
  local newest
  newest="$(readelf --version-info "$2" 2>/dev/null | grep -o 'GLIBC_[0-9.]*' | sort -V | tail -1)" || fail "$1 holds a program that does not say which glibc it needs"
  [ "$(printf '%s\n' GLIBC_2.27 "$newest" | sort -V | tail -1)" = GLIBC_2.27 ] || fail "$1 needs $newest; build it with lint/linux-dotnet.sh"
}

# The first bytes of a program say its format and its processor.
expect_program() {
  local program="$scratch/program" platform="$3" start
  manifest "$1" "$2" > "$program"
  start="$(od -An -v -tx1 -N 20 "$program" | tr -d ' \n')"
  # A Windows program says its processor in a header whose place is at byte 60.
  case "$start" in 4d5a*) start="pe$(od -An -v -tx1 -j "$(od -An -tu4 -j 60 -N 4 "$program" | tr -d ' ')" -N 6 "$program" | tr -d ' \n')" ;; esac
  case "$platform $start" in
    'linux-x64 7f454c460201'*3e00 | 'linux-arm64 7f454c460201'*b700) expect_old_glibc "$1" "$program" ;;
    'osx-x64 cffaedfe07000001'* | 'osx-arm64 cffaedfe0c000001'* | 'win-x64 pe504500006486') ;;
    *) fail "$1 holds in $2 no program for $platform; it starts with ${start:-nothing}" ;;
  esac
}

# The files that `dotnet dydo.dll` needs, by the names in dydo.deps.json. Whether they work, lint/start-tool.sh finds out.
expect_managed_files() {
  local package="$1" folder="$2" held="$3" path assemblies
  assemblies="$(manifest "$package" "$folder/dydo.deps.json" | grep -o '"[^"]*\.dll"' | tr -d '"' | sed -E 's|.*/([^/]+/[^/]+\.resources\.dll)$|\1|; t; s|.*/||' | sort -u)" ||
    fail "$package names no assembly in dydo.deps.json"
  for path in dydo.runtimeconfig.json $assemblies; do
    grep -q -x -F "$folder/$path" <<<"$held" || fail "$package lacks $folder/$path"
  done
}

# What `dotnet tool` reads in each of dydo's packages, and the program it then starts.
check_tool() {
  local name nuspec actual settings platform notices=hashing
  name="$(basename "$1" | sed -E 's/\.[0-9]+\.[0-9]+\.[0-9]+.*$//')"
  nuspec="$(manifest "$1" "$name.nuspec")" || exit 1
  actual="$(entries "$1")" || exit 1
  settings="$(manifest "$1" '*/DotnetToolSettings.xml')" || exit 1
  platform="${name#dydo.}"
  case "$name" in
    dydo)
      [ "$(grep -o 'RuntimeIdentifier="[^"]*" Id="[^"]*"' <<<"$settings")" = "$(for platform in linux-x64 linux-arm64 osx-x64 osx-arm64 linux-musl-x64 linux-musl-arm64 any; do echo "RuntimeIdentifier=\"$platform\" Id=\"dydo.$platform\""; done)" ] ||
        fail "$1 does not name exactly dydo's platform packages: $settings"
      ;;
    dydo.any | dydo.linux-musl-*)
      grep -q 'EntryPoint="dydo.dll" Runner="dotnet"' <<<"$settings" || fail "$1 does not run on the installed .NET"
      expect_managed_files "$1" "tools/net10.0/$platform" "$actual"
      expect_viewer_headers "$1" "tools/net10.0/$platform/dydo.dll"
      ;;
    *)
      grep -q 'EntryPoint="dydo" Runner="executable"' <<<"$settings" || fail "$1 does not start a native program"
      grep -q -x "tools/net10.0/$platform/dydo" <<<"$actual" || fail "$1 holds no dydo program"
      if grep -q -E '\.(dbg|pdb|dll)$|\.dSYM/' <<<"$actual"; then fail "$1 holds debug symbols or assemblies"; fi
      expect_program "$1" "tools/net10.0/$platform/dydo" "$platform"
      expect_viewer_headers "$1" "tools/net10.0/$platform/dydo"
      notices=runtime
      ;;
  esac
  if grep -q -i 'Dydo.Analyzers' <<<"$nuspec"; then fail "$1 names Dydo.Analyzers"; fi
  if grep -q -i 'Dydo.Analyzers' <<<"$actual"; then fail "$1 carries Dydo.Analyzers"; fi
  expect_notices "$1" "$actual" "$notices"
}

check_archive() {
  local actual platform program=dydo
  platform="$(basename "$1" | sed -E 's/^dydo-//; s/\.(tar\.gz|zip)$//')"
  case "$platform" in win-*) program=dydo.exe ;; esac
  actual="$(entries "$1")" || exit 1
  grep -q -x -F "$program" <<<"$actual" || fail "$1 holds no dydo program"
  expect_program "$1" "$program" "$platform"
  expect_viewer_headers "$1" "$program"
  expect_notices "$1" "$actual" runtime
}

check_plugin() {
  local manifest
  expect_entries "$1" "package/LICENSE
package/README.md
package/bin/dydo-check-structure.mjs
package/bin/dydo-check-test-placement.mjs
package/index.d.mts
package/index.mjs
package/package.json
package/plugin.mjs"
  manifest="$(tar -xzOf "$1" package/package.json)" || fail "$1 has no readable package.json"
  if grep -q -E '"(dependencies|bundleDependencies|bundledDependencies)"' <<<"$manifest"; then
    fail "$1 declares a dependency it would ship"
  fi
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
