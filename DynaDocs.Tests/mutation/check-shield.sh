#!/bin/bash
# A precondition of dydo's mutation route: DYTEST runs it inside the sandbox and starts no campaign unless it prints a version.
wrong=""
[ -z "${DISPLAY-}${WAYLAND_DISPLAY-}${DBUS_SESSION_BUS_ADDRESS-}" ] || wrong="$wrong a display or session bus is set;"
[ -z "$(ls -A /run 2>/dev/null)" ] || wrong="$wrong services of this machine are in reach under /run;"
writable=$(awk '$6 ~ /^rw/ { print $5 }' /proc/self/mountinfo | grep -vE '^/(proc|dev|run|tmp|var/tmp)(/|$)|/\.dytest(/|$)' | tr '\n' ' ')
[ -z "$writable" ] || wrong="$wrong these can be written: $writable;"
[ "$(cat /proc/1/comm 2>/dev/null)" = bwrap ] || wrong="$wrong other processes are in reach;"
if [ -n "$wrong" ]; then
  echo "dydo's mutation shield is off:$wrong start the campaign with DynaDocs.Tests/mutation/run.sh BASE" >&2
  exit 1
fi
echo 1.0
