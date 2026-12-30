#!/bin/sh
set -eu
umask 077
access=/tmp/access.json

allow() {
  printf '{"name":"%s","credentials":[{"accessKey":"%s","secretKey":"%s"}],"actions":[%s]}' "$1" "$1" "$2" "$3"
}

{
  printf '{"identities":['
  allow evidence "$EVIDENCE_STORAGE_KEY" '"Read:incoming","Write:incoming","List:incoming","Read:checked","Write:checked","List:checked","Write:locked","Read:models","Write:models"'
  printf ','
  allow vision "$VISION_STORAGE_KEY" '"Read:incoming","Read:checked","Write:checked","Read:models"'
  printf ']}'
} > "$access"

weed server -dir="${STORAGE_FOLDER:-/data}" -ip=127.0.0.1 -ip.bind=0.0.0.0 \
  -master.volumeSizeLimitMB="${STORAGE_PART_MB:-1024}" -volume.max="${STORAGE_PARTS:-0}" \
  -volume.preStopSeconds="${STORAGE_STOP_SECONDS:-1}" \
  -filer -filer.encryptVolumeData -filer.exposeDirectoryData=false \
  -s3 -s3.config="$access" -s3.port=8333 -s3.autoCreateBucket=false -s3.iam=false &
server=$!
trap 'kill -TERM "$server"; wait "$server"' TERM INT

ready=/tmp/ready
rm -f "$ready"
until echo 's3.bucket.list' | weed shell -master=127.0.0.1:9333 -filer=127.0.0.1:8888 > "$ready.list" 2>&1 && ! grep -qi 'error' "$ready.list"; do
  kill -0 "$server"
  sleep 1
done
for place in incoming checked locked models; do
  grep -q "^ *$place[[:space:]]" "$ready.list" || echo "s3.bucket.create -name=$place" | weed shell -master=127.0.0.1:9333 -filer=127.0.0.1:8888
done
touch "$ready"
wait "$server"
