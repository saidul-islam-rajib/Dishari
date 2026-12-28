#!/bin/sh
set -eu
secrets=$1
shift
here=$(cd "$(dirname "$0")" && pwd)
images=$(mktemp)
trap 'rm -f "$images"' EXIT
sed -n 's/^ *"\([a-z]*\)": *"\([^"]*\)",*$/IMAGE_\1=\2/p' "$here/../config/images.json" > "$images"
docker compose --file "$here/compose.yml" --env-file "$images" --env-file "$secrets" "$@"
