#!/bin/sh
set -u
project=$1
results=$2
dotnet "tests/$project/bin/Debug/net10.0/$project.dll" \
  --timeout 10m --results-directory "$results" --coverlet-file-prefix "$project" \
  --coverlet --coverlet-output-format cobertura \
  --coverlet-include '[Platform.*]*' \
  > "$results/$project.log" 2>&1
status=$?
[ "$status" -eq 0 ] || cat "$results/$project.log"
echo "$project: exit code $status"
[ "$status" -eq 0 ]
