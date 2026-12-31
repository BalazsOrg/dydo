#!/bin/bash
# Mutation testing of dydo's own code, behind a shield: DynaDocs.Tests/mutation/run.sh BASE
# A campaign runs the changed code with deliberate faults, as you, and DYTEST 0.2.0 keeps it from the network alone. One opened an editor
# on a desktop (DYD-4301). Here it gets no display, no process outside its own, no service under /run, and every disk read-only but .dytest.
# dydo/guides/testing-mutation.md says how to prepare the machine and how to read the result.
set -eu
[ $# = 1 ] || { echo "usage: $0 BASE" >&2; exit 2; }
root=$(git -C "$(dirname "$0")" rev-parse --show-toplevel)
bin="$root/.dytest/shield/bin"
mkdir -p "$bin"
cp "$root/DynaDocs.Tests/mutation/bwrap" "$bin/bwrap"
# What .NET and scripts open files with: each writes the call down, opens nothing and fails.
for opener in xdg-open gnome-open gio kfmclient; do
  printf '#!/bin/sh\necho "%s $*" >> "%s"\nexit 1\n' "$opener" "$root/.dytest/shield/calls" > "$bin/$opener"
done
chmod +x "$bin"/*
: > "$root/.dytest/shield/calls"
code=0
env -u DISPLAY -u WAYLAND_DISPLAY -u DBUS_SESSION_BUS_ADDRESS -u XAUTHORITY DYDO_SHIELD_ROOT="$root" PATH="$bin:$PATH" \
  dytest run --mutate --since "$1" --profile "$root/dytest.profile.json" || code=$?
if [ -s "$root/.dytest/shield/calls" ]; then
  echo "The shield kept these calls from the desktop:"
  cat "$root/.dytest/shield/calls"
fi
exit "$code"
