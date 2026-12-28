#!/usr/bin/env bash
set -euo pipefail

service="$1"
name="$2"
root="$(git rev-parse --show-toplevel)"
project="$root/src/Services/$service/Platform.$service.Infrastructure"
folder="$project/Persistence/Migrations"

cd "$root"
dotnet tool restore > /dev/null
dotnet ef migrations add "$name" --project "$project" --output-dir Persistence/Migrations
sed --in-place --regexp-extended '1s/^\xEF\xBB\xBF//; /^\s*\/\//d; /^#pragma warning/d; /^#nullable/d' "$folder"/*.cs

cat > "$folder/.editorconfig" <<'RULES'
[*.cs]
generated_code = true
RULES
