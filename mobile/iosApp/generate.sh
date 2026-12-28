#!/bin/sh
set -eu
cd "$(dirname "$0")"
read_config() {
  plutil -extract "$2" raw -o - "../../config/$1.json"
}
APP_NAME=$(read_config branding name)
APP_ID=$(read_config branding appId)
APP_VERSION=$(read_config app version)
BUILD_NUMBER=${BUILD_NUMBER:-1}
export APP_NAME APP_ID APP_VERSION BUILD_NUMBER
xcodegen generate
