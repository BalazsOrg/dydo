#!/usr/bin/env bash
# Usage: build-programs.sh <platform>...
# Builds dydo's native program for each platform named, as dydo-<platform>.tar.gz here and as its NuGet package in nupkg/.
# GitHub seldom has a Mac free, so one Mac builds both of its programs. Each starts from a tree without the other's output:
# a pack in a used folder can carry debug symbols, or make a package that needs an installed .NET (DYD-4871).
set -euo pipefail
cd "$(dirname "$0")/.."
[ "$#" -gt 0 ] || { echo "build-programs: no platform named" >&2; exit 1; }
for platform in "$@"; do
  case "$platform" in
    # In the image .NET itself is built in; linux-dotnet.sh says why.
    linux-*) dotnet=(bash lint/linux-dotnet.sh "$platform") ;;
    osx-*) dotnet=(dotnet) ;;
    *) echo "build-programs: $platform is not built here" >&2; exit 1 ;;
  esac
  rm -rf bin obj publish
  "${dotnet[@]}" publish DynaDocs.csproj -c Release -r "$platform" --self-contained -o publish
  tar -czvf "dydo-$platform.tar.gz" -C publish .
  "${dotnet[@]}" pack DynaDocs.csproj -c Release -r "$platform" -p:PlatformPackages=true -o nupkg
done
