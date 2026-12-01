#!/usr/bin/env bash
set -euo pipefail
# Let a GNOME Wayland session present the camp directly. Explicit engine options
# (including headless tests and a selected display driver) keep their usual meaning.
if (( $# == 0 )) && [[ ${XDG_SESSION_TYPE:-} == wayland && -n ${WAYLAND_DISPLAY:-} ]]; then
  set -- --display-driver wayland
fi
exec "$(dirname -- "$0")/AbyssalLegacy.x86_64" "$@" -- --camp
