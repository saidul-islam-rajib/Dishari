#!/bin/bash
. "$(dirname "$0")/common.sh"
declare -A failing tried

find_newest_time() {
  local newest
  newest=$(list_copies "$1" | tail -1) || true
  if [ -z "$newest" ]; then echo 0; else stat --format %Y "$copies/$1/$newest"; fi
}

report() {
  local database=$1 body
  body="backup_last_success_timestamp_seconds $(find_newest_time "$database")
backup_failing ${failing[$database]:-0}
"
  (
    exec 3<> "/dev/tcp/${REPORT_HOST:-reports}/${REPORT_PORT:-9091}"
    printf 'PUT /metrics/job/backup/database/%s HTTP/1.0\r\nContent-Length: %s\r\n\r\n%s' "$database" "${#body}" "$body" >&3
    cat <&3 > /dev/null
  ) 2> /dev/null || echo "The state of the backup could not be reported." >&2
}

is_due() {
  local due
  due=$(date -u -d "today ${BACKUP_TIME:-19:30}" +%s)
  [ "$due" -le "$(date +%s)" ] || due=$((due - 86400))
  [ "$(find_newest_time "$1")" -lt "$due" ]
}

while true; do
  for database in ${BACKUP_DATABASES:?}; do
    if is_due "$database" && [ $(($(date +%s) - ${tried[$database]:-0})) -ge "${BACKUP_RETRY_SECONDS:-600}" ]; then
      tried[$database]=$(date +%s)
      if "$(dirname "$0")/backup.sh" "$database"; then failing[$database]=0; else failing[$database]=1; fi
    fi
    report "$database"
  done
  sleep 30 &
  wait $!
done
