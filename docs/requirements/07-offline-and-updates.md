# Offline and updates

[All requirement areas](README.md)

## REQ-092: Limited offline mode

**Status:** In development · **Agreed:** Decided

Saved warnings work without internet. Features that need internet are out of service.

**Example:** Karim's data pack runs out at Place D. Saved holes still warn him. Only the features that need internet stop.

**How to check:** In flight mode with GPS on, saved holes still warn.

## REQ-093: Same warning accuracy offline for saved holes

**Status:** Ready to test · **Agreed:** Decided

New holes from others arrive only after reconnecting.

**Example:** Nila has internet and Jamal has none. They ride the same road together and get the same warnings for the holes saved on both phones.

**How to check:** The same ride online and offline gives the same warnings for saved holes.

## REQ-094: Show what needs internet

**Status:** Ready to test · **Agreed:** Decided

A banner or toast if needed, or the feature is not shown. Suggested: greyed out with "Needs internet", and no pop-ups while riding.

**Example:** Karim opens the app with no internet. "Live vehicles" is grey and says "Needs internet", so he doesn't think the app is broken.

**How to check:** Offline, no internet feature looks broken.

## REQ-095: Old data is fine offline, then updates at once

**Status:** In development · **Agreed:** Decided

Everything updates as soon as the internet returns.

**Example:** Karim is offline all morning and uses yesterday's holes. When his internet returns, three new holes appear without him touching anything.

**How to check:** A new hole appears without any tap after reconnecting.

## REQ-096: Smooth updates in the background

**Status:** In development · **Agreed:** Suggested, then approved

No loading screen, only changes downloaded, nearest road first, old data kept until the new data is complete.

**Example:** Karim's app is updating when he rides into a place with no signal. The old holes keep working, and the update finishes later.

**How to check:** Cutting the internet halfway through an update breaks nothing.

## REQ-097: Reports made offline are sent later

**Status:** Ready to test · **Agreed:** Suggested, then approved

Sent once, without duplicates.

**Example:** Karim reports a hole with no internet. At home his phone joins the Wi-Fi and sends it once, not twice.

**How to check:** An offline report arrives exactly once.

## REQ-098: Say "No warnings available here"

**Status:** Ready to test · **Agreed:** Suggested, then approved

When no map is saved for the area. Can't be turned off.

**Example:** Karim enters an area his phone has no map for. The app says "No warnings available here", so he doesn't think the road is safe.

**How to check:** Entering an unsaved area shows and signals the message.

## REQ-099: Show "Last updated" time

**Status:** Ready to test · **Agreed:** Suggested, then approved

Small text, no reminder.

**Example:** Before riding, Karim sees "Last updated 2 hours ago" in small text and knows how fresh the data is.

**How to check:** The time matches the last update.
