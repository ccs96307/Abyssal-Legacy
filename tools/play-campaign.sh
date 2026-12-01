#!/usr/bin/env bash
set -euo pipefail
release_dir="$(cd "$(dirname -- "$0")" && pwd)"

if [[ ${1:-} == --safe-windowed ]]; then
  export ABYSSAL_WINDOWED=1
  shift
  set -- --windowed "$@"
fi

# Preserve explicit diagnostics and game arguments. Prefer the native compositor
# on Wayland rather than routing the first frame through Xwayland.
choose_driver=true
for arg in "$@"; do
  case "$arg" in
    --headless|--display-driver|--display-driver=*) choose_driver=false; break ;;
    --) break ;;
  esac
done

if "$choose_driver"; then
  if [[ ${XDG_SESSION_TYPE:-} == wayland && -n ${WAYLAND_DISPLAY:-} ]]; then
    set -- --display-driver wayland "$@"
  elif [[ -n ${DISPLAY:-} ]]; then
    set -- --display-driver x11 "$@"
  elif [[ -n ${WAYLAND_DISPLAY:-} ]]; then
    set -- --display-driver wayland "$@"
  fi
fi

exec "$release_dir/AbyssalLegacy.x86_64" "$@"
