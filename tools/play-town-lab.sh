#!/usr/bin/env bash
set -euo pipefail
release_dir="$(cd "$(dirname -- "$0")" && pwd)"
engine_args=()
while (( $# > 0 )) && [[ $1 != -- ]]; do
  engine_args+=("$1")
  shift
done
if (( $# > 0 )); then shift; fi
exec "$release_dir/PlayCampaign.sh" "${engine_args[@]}" -- --town-lab "$@"
