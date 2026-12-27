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

# A Linux program asks for the glibc it was linked against, or a later one, and .NET 10 supports Linux from 2.27 on.
expect_old_glibc() {
  local program newest
  command -v readelf >/dev/null || fail "readelf is missing, so nothing can tell which glibc $1 needs"
  program="$(mktemp)"
  manifest "$1" "$2" > "$program"
  newest="$(readelf --version-info "$program" 2>/dev/null | grep -o 'GLIBC_[0-9.]*' | sort -V | tail -1 || true)"
  rm "$program"
  [ "$(printf '%s\n' GLIBC_2.27 "$newest" | sort -V | tail -1)" = GLIBC_2.27 ] || fail "$1 needs $newest; build it with lint/linux-dotnet.sh"
}

# What `dotnet tool` reads in each of dydo's packages, and the program it then starts.
check_tool() {
  local name nuspec actual settings platform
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
      grep -q -x "tools/net10.0/$platform/dydo.dll" <<<"$actual" || fail "$1 holds no dydo program"
      ;;
    *)
      grep -q 'EntryPoint="dydo" Runner="executable"' <<<"$settings" || fail "$1 does not start a native program"
      grep -q -x "tools/net10.0/$platform/dydo" <<<"$actual" || fail "$1 holds no dydo program"
      if grep -q -E '\.(dbg|pdb|dll)$|\.dSYM/' <<<"$actual"; then fail "$1 holds debug symbols or assemblies"; fi
      case "$platform" in linux-*) expect_old_glibc "$1" "tools/net10.0/$platform/dydo" ;; esac
      ;;
  esac
  if grep -q -i 'Dydo.Analyzers' <<<"$nuspec"; then fail "$1 names Dydo.Analyzers"; fi
  if grep -q -i 'Dydo.Analyzers' <<<"$actual"; then fail "$1 carries Dydo.Analyzers"; fi
  expect_notices "$1" "$actual"
}

check_archive() {
  local actual
  actual="$(entries "$1")" || exit 1
  grep -q -x -E 'dydo(\.exe)?' <<<"$actual" || fail "$1 holds no dydo program"
  case "$(basename "$1")" in dydo-linux-*) expect_old_glibc "$1" dydo ;; esac
  expect_notices "$1" "$actual"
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
