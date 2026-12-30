#!/bin/bash
. "$(dirname "$0")/common.sh"
database=${1:?Name the database}
folder=${copies:?}/$database
mkdir -p "$folder"
name=$(date -u +%Y-%m-%dT%H-%M-%SZ).dump
next=$folder/.next
trap 'rm -f "${folder:?}/.next" "${folder:?}/.next.seal"' EXIT

size=$(psql --dbname "$database" --tuples-only --no-align --command "select pg_database_size('$database')")
free=$(df --output=avail --block-size=1 "$folder" | tail -1)
[ "$free" -gt "$size" ] || fail "The disk is too full for a copy of $database."

pg_dump --dbname "$database" --format=custom | encrypt > "$next" || fail "The copy of $database could not be written."
sign "$next" > "$next.seal"

check=${database}_restore_check
dropdb --if-exists --force "$check"
create_database "$check" "$database"
(restore_copy "$next" "$check" "$database") || {
  dropdb --force "$check"
  fail "The copy of $database could not be restored."
}
dropdb --force "$check"

mv "$next.seal" "$folder/$name.seal"
mv "$next" "$folder/$name"
oldest=$(date -u -d "${BACKUP_DAYS:-30} days ago" +%Y-%m-%dT%H-%M-%SZ).dump
list_copies "$database" | while read -r copy; do
  if [[ "$copy" < "$oldest" ]]; then
    rm -f "${folder:?}/${copy:?}" "${folder:?}/${copy:?}.seal"
  fi
done
echo "Copied and test-restored $database as $name."
