#!/bin/sh
set -eu
cd "$(dirname "$0")"
read_config() {
  plutil -extract "$2" raw -o - "../../config/$1.json"
}
APP_NAME=$(read_config branding name)
APP_ID=$(read_config branding appId)
APP_VERSION=$(read_config app version)
LOCATION_REASON=$(python3 -c '
import json, sys
print(json.load(open(sys.argv[1]))["app.location_reason"].replace("{name}", sys.argv[2]))' ../../config/languages/en.json "$APP_NAME")
BUILD_NUMBER=${BUILD_NUMBER:-1}
GOOGLE_MAPS_IOS_KEY=${GOOGLE_MAPS_IOS_KEY:-}
export APP_NAME APP_ID APP_VERSION LOCATION_REASON GOOGLE_MAPS_IOS_KEY BUILD_NUMBER
xcodegen generate
