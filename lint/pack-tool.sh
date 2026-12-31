#!/usr/bin/env bash
# Usage: pack-tool.sh <folder> [<dotnet pack argument>...]
# Packs dydo's NuGet packages that hold no native program: the small `dydo` package and those that run on the
# installed .NET. Each native one is packed on its own system: dotnet pack -r <platform> -p:PlatformPackages=true.
set -euo pipefail
folder="$1"
shift
cd "$(dirname "$0")/.."
dotnet pack DynaDocs.csproj -c Release -p:PlatformPackages=true -o "$folder" "$@"
for platform in any linux-musl-x64 linux-musl-arm64; do
  dotnet pack DynaDocs.csproj -c Release -p:PlatformPackages=true -r "$platform" -o "$folder" "$@"
done
