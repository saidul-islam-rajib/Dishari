#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
export TESTINGPLATFORM_TELEMETRY_OPTOUT=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
read_image() {
  sed -n "s/^ *\"$1\": *\"\([^\"]*\)\",*$/\1/p" config/images.json
}
monitoring=$PWD/deploy/monitoring
docker run --rm --volume "$monitoring:/monitoring:ro" --entrypoint promtool "$(read_image metrics)" test rules /monitoring/alerts.test.yml
docker run --rm --volume "$monitoring:/monitoring:ro" --entrypoint promtool "$(read_image metrics)" check config /monitoring/metrics.yml
docker run --rm --volume "$monitoring:/monitoring:ro" --entrypoint amtool "$(read_image alerts)" check-config /monitoring/alerting.yml
docker run --rm --volume "$monitoring:/monitoring:ro" "$(read_image telemetry)" validate --config=/monitoring/telemetry.yml
dotnet run --project tests/Platform.Deploy.Checks -- --timeout 20m "$@"
