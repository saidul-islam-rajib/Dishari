#!/bin/sh
set -eu
cd "$(dirname "$0")"
id=$(plutil -extract appId raw -o - ../../config/branding.json)
phone=$(xcrun simctl list devices available --json | plutil -convert json -o - - | python3 -c '
import json, sys
devices = [device for group in json.load(sys.stdin)["devices"].values() for device in group]
print(next(device["udid"] for device in devices if device["name"].startswith("iPhone")))')
xcodebuild build -project iosApp.xcodeproj -scheme iosApp -configuration Debug -destination "id=$phone" -derivedDataPath DerivedData CODE_SIGNING_ALLOWED=NO -quiet
xcrun simctl bootstatus "$phone" -b
xcrun simctl install "$phone" DerivedData/Build/Products/Debug-iphonesimulator/iosApp.app
open_app() {
  process=$(xcrun simctl launch "$phone" "$id" | sed 's/.*: //')
  sleep "${WATCH_SECONDS:-10}"
  kill -0 "$process"
}
open_app
xcrun simctl terminate "$phone" "$id"
open_app
xcrun simctl io "$phone" screenshot DerivedData/screen.png
xcrun simctl shutdown "$phone"
