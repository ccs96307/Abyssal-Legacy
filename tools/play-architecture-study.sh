#!/usr/bin/env bash
set -euo pipefail
release_dir="$(cd "$(dirname -- "$0")" && pwd)"
exec "$release_dir/PlayTownLab.sh" "$@" -- --reference --walk
