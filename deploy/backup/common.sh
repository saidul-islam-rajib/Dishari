set -euo pipefail
umask 077
copies=${BACKUP_FOLDER:-/backups}
export BACKUP_KEY

fail() {
  echo "$1" >&2
  exit 1
}

sign() {
  local key
  key=$(printf 'seal:%s' "$BACKUP_KEY" | openssl dgst -sha256 -r | cut -d ' ' -f 1)
  openssl dgst -sha256 -mac HMAC -macopt "hexkey:$key" -r "$1" | cut -d ' ' -f 1
}

encrypt() {
  openssl enc -aes-256-ctr -pbkdf2 -iter 600000 -salt -pass env:BACKUP_KEY
}

decrypt() {
  openssl enc -d -aes-256-ctr -pbkdf2 -iter 600000 -pass env:BACKUP_KEY -in "$1"
}

list_copies() {
  find "$copies/$1" -name '*.dump' -printf '%f\n' 2> /dev/null | sort
}

create_database() {
  createdb --owner "$2" "$1"
  psql --dbname "$1" --quiet --variable "name=$1" <<< 'revoke all on database :"name" from public'
}

restore_copy() {
  local copy=$1 target=$2 owner=$3
  [ -f "$copy" ] && [ -f "$copy.seal" ] || fail "The copy or its seal is missing."
  [ "$(sign "$copy")" = "$(cat "$copy.seal")" ] || fail "The copy is damaged, or the key is wrong."
  decrypt "$copy" | pg_restore --dbname "$target" --no-owner --role "$owner" --exit-on-error --single-transaction
}
