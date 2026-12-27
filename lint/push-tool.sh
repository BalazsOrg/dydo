#!/usr/bin/env bash
# Usage: push-tool.sh <folder> <version> <source>, with the source's key in NUGET_API_KEY.
# `dotnet tool` reads the small `dydo` package, then fetches the package it names for the platform. So those go
# first, and `dydo` only once the source hands out every one. A release that stops before that changes nothing for
# a user, and running it again finishes it.
set -euo pipefail
folder="$1" version="$2" source="$3"

fail() {
  echo "push-tool: $1" >&2
  exit 1
}

push() {
  dotnet nuget push "$folder/$1.$version.nupkg" --source "$source" --api-key "$NUGET_API_KEY" --skip-duplicate
}

# NuGet caches a version list for 30 minutes, so each look gets a cache of its own.
handed_out() {
  local scratch found=0
  scratch="$(mktemp -d)"
  answer="$(NUGET_HTTP_CACHE_PATH="$scratch/http" dotnet package download "$1@$version" --source "$source" --output "$scratch/package" 2>&1)" || found=1
  rm -rf "$scratch"
  return "$found"
}

names="$(unzip -p "$folder/dydo.$version.nupkg" '*/DotnetToolSettings.xml' | grep -o 'Id="[^"]*"' | cut -d'"' -f2)" ||
  fail "$folder/dydo.$version.nupkg names no platform packages"
for name in $names; do
  [ -f "$folder/$name.$version.nupkg" ] || fail "$folder lacks $name.$version.nupkg; nothing was pushed"
done
for name in $names; do push "$name"; done
for name in $names; do
  looks=0
  until handed_out "$name"; do
    looks=$((looks + 1))
    [ "$looks" -lt 60 ] || fail "$source does not hand out $name $version after 30 minutes; dydo was not pushed. Run this job again. Its last answer: $answer"
    sleep 30
  done
done
push dydo
