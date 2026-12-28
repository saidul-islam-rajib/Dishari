#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
grep -rl --include='*.csproj' 'Microsoft.NET.Sdk.Web' src | while read -r project; do
  dotnet publish "$project" --configuration Release -t:PublishContainer "$@" < /dev/null
done
cd web/admin
pnpm install --frozen-lockfile
pnpm build
docker build --tag dashboard .
