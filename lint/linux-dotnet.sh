#!/usr/bin/env bash
# Usage: linux-dotnet.sh <linux-x64|linux-arm64> <dotnet argument>..., with that platform's -r among them
# Builds a native Linux program in the image that .NET 10 itself is built in. It links against glibc 2.27 there, so the
# program starts on every glibc Linux .NET 10 supports on x64 and arm64; on the runner it would need the runner's own, newer glibc.
# The digests are those in dotnet/runtime, release/10.0, eng/pipelines/common/templates/pipeline-with-resources.yml.
# Take its current ones whenever RuntimeFrameworkVersion in DynaDocs.csproj goes up, and check dotnet-notices.sha256.
set -euo pipefail
platform="$1"
shift
images=mcr.microsoft.com/dotnet-buildtools/prereqs
case "$platform" in
  linux-x64) image="$images:azurelinux-3.0-net10.0-cross-amd64@sha256:3d9b12839eb1352678e577c3fada879ea1e92fe5923da4d260786e7b6d7b0075" ;;
  linux-arm64) image="$images:azurelinux-3.0-net10.0-cross-arm64@sha256:15c15aac729f136bc69c32bdb2582324a226f19bcabf24cb4d283b1bacbc2ff9" ;;
  *) echo "linux-dotnet: no build image for $platform" >&2; exit 1 ;;
esac
cd "$(dirname "$0")/.."
packages="$HOME/.nuget/packages"
mkdir -p "$packages"
# The image runs as the caller, without a capability, and sees the checkout, the SDK (read-only) and the NuGet cache.
docker run --rm --user "$(id -u):$(id -g)" --cap-drop ALL --security-opt no-new-privileges \
  --volume "$PWD:$PWD" --workdir "$PWD" --volume "$DOTNET_ROOT:$DOTNET_ROOT:ro" --volume "$packages:$packages" \
  --env DOTNET_ROOT --env NUGET_PACKAGES="$packages" --env HOME=/tmp --env DOTNET_NOLOGO=1 --env DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  "$image" "$DOTNET_ROOT/dotnet" "$@" -p:SysRoot="/crossrootfs/${platform#linux-}" -p:LinkerFlavor=lld
