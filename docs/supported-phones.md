# Supported phones

| | Android | iPhone |
| --- | --- | --- |
| Oldest system | Android 8.0 | iOS 17 |
| Set in | `minSdk` in [libs.versions.toml](../mobile/gradle/libs.versions.toml) | `IPHONEOS_DEPLOYMENT_TARGET` in [project.yml](../mobile/iosApp/project.yml) |

The stores don't offer the app to older phones.

| Missing part | What happens |
| --- | --- |
| Exact location (GPS) | No warnings. The map, account and reports by hand work. |
| Motion sensors | The phone can't feel bumps. Warnings work. |
| Vibration | Voice and text warnings work. |
| Google services | The test map is shown instead of Google Maps. |

The app says this once when it opens, and keeps it on the Settings page (REQ-238).

Admins set the lowest app version on the dashboard. An older app says that it needs an update, also without internet, and keeps showing what it has saved (REQ-148).
