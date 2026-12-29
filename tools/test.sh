#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
export TESTINGPLATFORM_TELEMETRY_OPTOUT=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
results=artifacts/tests
minimum=$(sed -n 's/.*"minimumLineCoverage": *\([0-9]*\).*/\1/p' config/test-limits.json)
rm -rf "$results" artifacts/coverage
dotnet build
mkdir -p "$results"
find tests -name '*.Tests.csproj' -exec basename {} .csproj \; | sort | xargs -P "${PARALLEL_TESTS:-3}" -I PROJECT \
  tools/test-project.sh PROJECT "$PWD/$results"
dotnet tool restore
dotnet reportgenerator "-reports:$results/**/*cobertura*.xml" -targetdir:artifacts/coverage "-reporttypes:TextSummary;Html" "-assemblyfilters:-*.Tests;-Platform.Testing;-Platform.Sample*" "-classfilters:-JasperFx.Generated.*" "minimumCoverageThresholds:lineCoverage=${MINIMUM_LINE_COVERAGE:-$minimum}"
