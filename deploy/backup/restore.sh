#!/bin/bash
. "$(dirname "$0")/common.sh"
database=${1:?Name the database that was copied}
target=${2:?Name the database to restore into}
name=${3:-$(list_copies "$database" | tail -1)}
[ -n "$name" ] || fail "There is no copy of $database."
exists=$(psql --dbname postgres --tuples-only --no-align --variable "name=$target" <<< "select count(*) from pg_database where datname = :'name'")
[ "$exists" -ne 0 ] || create_database "$target" "$database"
tables=$(psql --dbname "$target" --tuples-only --no-align --command "select count(*) from pg_class join pg_namespace on pg_namespace.oid = relnamespace where relkind in ('r', 'p') and nspname not in ('pg_catalog', 'information_schema') and not exists (select from pg_depend where objid = pg_class.oid and deptype = 'e')")
[ "$tables" -eq 0 ] || fail "$target already holds data. Restore into an empty database."
restore_copy "$copies/$database/$name" "$target" "$database"
echo "Restored $name into $target."
