#!/bin/sh
set -eu
create_key() {
  openssl rand -base64 32
}
create_password() {
  openssl rand -hex 24
}
cat <<END
PUBLIC_ADDRESS=${PUBLIC_ADDRESS:?Set the address people use to reach the server}
ALERT_ADDRESS=${ALERT_ADDRESS:?Set the address that receives alerts}
DATABASE_PASSWORD=$(create_password)
ACCOUNTS_DATABASE_PASSWORD=$(create_password)
LIVE_DATABASE_PASSWORD=$(create_password)
EVIDENCE_DATABASE_PASSWORD=$(create_password)
SUPPORT_DATABASE_PASSWORD=$(create_password)
IDENTITY_DATABASE_PASSWORD=$(create_password)
RIDES_DATABASE_PASSWORD=$(create_password)
TRACKING_DATABASE_PASSWORD=$(create_password)
PAYMENTS_DATABASE_PASSWORD=$(create_password)
TALK_DATABASE_PASSWORD=$(create_password)
REDIS_PASSWORD=$(create_password)
PLACES_PASSWORD=$(create_password)
TRACKING_CALL_KEY=$(create_password)
SUPPORT_CALL_KEY=$(create_password)
EVIDENCE_STORAGE_KEY=$(create_password)
VISION_STORAGE_KEY=$(create_password)
CHARTS_PASSWORD=$(create_password)
BACKUP_KEY=$(create_key)
PERSONAL_DATA_KEY=$(create_key)
PERSONAL_DATA_INDEX_KEY=$(create_key)
SUPPORT_DATA_KEY=$(create_key)
SUPPORT_DATA_INDEX_KEY=$(create_key)
IDENTITY_DATA_KEY=$(create_key)
RIDES_DATA_KEY=$(create_key)
TRACKING_DATA_KEY=$(create_key)
IDENTITY_DATA_INDEX_KEY=$(create_key)
RIDES_DATA_INDEX_KEY=$(create_key)
TRACKING_DATA_INDEX_KEY=$(create_key)
PAYMENTS_DATA_KEY=$(create_key)
TALK_DATA_KEY=$(create_key)
PAYMENTS_DATA_INDEX_KEY=$(create_key)
TALK_DATA_INDEX_KEY=$(create_key)
TOKEN_SIGNING_KEY=$(openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 -outform DER | openssl pkcs8 -topk8 -nocrypt -inform DER -outform DER | openssl base64 -A)
TOKEN_ENCRYPTION_KEY=$(create_key)
OWNER_SETUP_CODE=$(create_key)
END
