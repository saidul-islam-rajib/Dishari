#!/bin/sh
set -u
project=$1
results=$2
longest=$(sed -n 's/.*"longestMinutes": *\([0-9]*\).*/\1/p' config/test-limits.json)
dotnet "tests/$project/bin/Debug/net10.0/$project.dll" \
  --timeout "${longest}m" --results-directory "$results" --coverlet-file-prefix "$project" \
  --coverlet --coverlet-output-format cobertura \
  --coverlet-include '[Platform.*]*' \
  > "$results/$project.log" 2>&1
status=$?
[ "$status" -eq 0 ] || cat "$results/$project.log"
echo "$project: exit code $status"
[ "$status" -eq 0 ]
