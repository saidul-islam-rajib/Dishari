#!/bin/sh
set -eu
cd "$(dirname "$0")"
id=$(plutil -extract appId raw -o - ../../config/branding.json)
phone=$(xcrun simctl list devices available --json | plutil -convert json -o - - | python3 -c '
import json, sys
devices = [device for group in json.load(sys.stdin)["devices"].values() for device in group]
print(next(device["udid"] for device in devices if device["name"].startswith("iPhone")))')
xcodebuild build -project iosApp.xcodeproj -scheme iosApp -configuration Debug -destination "id=$phone" -derivedDataPath DerivedData CODE_SIGN_IDENTITY=- -quiet
python3 - DerivedData/Build/Products/Debug-iphonesimulator/iosApp.app/Info.plist ../../config/phone-access.json <<'END'
import json, plistlib, sys
details = plistlib.load(open(sys.argv[1], "rb"))
asked = {key for key in details if key.startswith("NS") and key.endswith("UsageDescription")}
asked |= {"background " + mode for mode in details["UIBackgroundModes"]}
allowed = set(json.load(open(sys.argv[2]))["ios"])
sys.exit(f"Phone access differs from the agreed list: {sorted(asked ^ allowed)}" if asked != allowed else 0)
END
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
