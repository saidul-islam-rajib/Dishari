#!/bin/sh
set -eu
cd "$(dirname "$0")"
read_config() {
  plutil -extract "$2" raw -o - "../../config/$1.json"
}
APP_NAME=$(read_config branding name)
APP_ID=$(read_config branding appId)
APP_VERSION=$(read_config app version)
read_text() {
  python3 -c '
import json, sys
print(json.load(open(sys.argv[1]))[sys.argv[2]].replace("{name}", sys.argv[3]))' ../../config/languages/en.json "$1" "$APP_NAME"
}
LOCATION_REASON=$(read_text app.location_reason)
BACKGROUND_REASON=$(read_text app.background_reason)
CAMERA_REASON=$(read_text app.camera_reason)
FACE_REASON=$(read_text app.face_reason)
BUILD_NUMBER=${BUILD_NUMBER:-1}
GOOGLE_MAPS_IOS_KEY=${GOOGLE_MAPS_IOS_KEY:-}
export APP_NAME APP_ID APP_VERSION LOCATION_REASON BACKGROUND_REASON CAMERA_REASON FACE_REASON GOOGLE_MAPS_IOS_KEY BUILD_NUMBER
xcodegen generate
