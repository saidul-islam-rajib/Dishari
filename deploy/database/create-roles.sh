#!/bin/bash
set -euo pipefail

for service in ${DATABASE_SERVICES:?Name the services that have a database}; do
  variable=${service^^}_DATABASE_PASSWORD
  export ROLE=$service ROLE_PASSWORD=${!variable:?}
  psql --username "${POSTGRES_USER:?}" --dbname postgres --quiet --set ON_ERROR_STOP=1 <<'END'
\getenv role ROLE
\getenv password ROLE_PASSWORD
select format('create role %I', :'role') where not exists (select from pg_roles where rolname = :'role') \gexec
alter role :"role" login nosuperuser nocreatedb nocreaterole noreplication nobypassrls password :'password';
select format('create database %I owner %I', :'role', :'role') where not exists (select from pg_database where datname = :'role') \gexec
select format('revoke all on database %I from public', datname) from pg_database where datname <> 'template0' \gexec
END
done
