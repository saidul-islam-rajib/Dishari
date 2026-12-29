#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
grep -rl --include='*.csproj' 'Microsoft.NET.Sdk.Web' src | while read -r project; do
  dotnet publish "$project" --configuration Release -t:PublishContainer "$@" < /dev/null
done
version=$(sed -n 's/^version = "\(.*\)"$/\1/p' src/Services/Vision/pyproject.toml)
docker build ${EXTRA_CERTIFICATES:+--secret "id=certificates,src=$EXTRA_CERTIFICATES"} \
  --tag "platform-vision:$version" src/Services/Vision
cd web/admin
pnpm install --frozen-lockfile
pnpm build
docker build --tag dashboard .
