#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1
audit=2.10.1
accepted=$(sed -n 's/^ *"id": *"\([^"]*\)",*$/--ignore-vuln \1/p' config/known-weaknesses.json)
list=$(mktemp)
trap 'rm -f "$list"' EXIT

for folder in src/Services/Vision training; do
  uv export --quiet --locked --all-groups --no-emit-project --project "$folder" --output-file "$list" > /dev/null
  uvx "pip-audit@$audit" --require-hashes --disable-pip --requirement "$list" $accepted
done

dotnet restore --force
(cd web/admin && pnpm audit)
