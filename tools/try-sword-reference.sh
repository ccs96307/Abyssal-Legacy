#!/usr/bin/env bash
set -euo pipefail
release_dir="$(cd "$(dirname -- "$0")" && pwd)"
if (( $# == 0 )) && [[ ${XDG_SESSION_TYPE:-} == wayland && -n ${WAYLAND_DISPLAY:-} ]]; then
  set -- --display-driver wayland
fi
exec "$release_dir/AbyssalLegacy.x86_64" "$@" -- --sword-reference
