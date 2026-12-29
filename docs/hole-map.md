# Step 2: hole map and warnings

Step 2 is 40 tasks, one commit each, pushed in four groups of ten. It ends with saved holes that warn a rider by voice, text or vibration, with the phone in a pocket and without internet.

The warning distances, the opposite side and the lanes were changed later. See [Step 3a](lane-warnings.md).

## Defaults

| Topic | Default |
| --- | --- |
| Service | One new service, Live, holds the hole map. Trip tracking and chat join it in later steps, as planned in [Architecture](architecture.md). |
| Name in code | A danger is anything that can warn: a hole, water, a speed breaker, a rail crossing. |
| Which side of the road | Each danger keeps the direction of travel it affects, or both directions. The app compares it with the way the rider moves (REQ-005). |
| Road lines | The app learns them from our own staff rides. Roads are never traced from Google's map, because its [terms](https://cloud.google.com/archive/maps-platform/terms-20250130) forbid that. Until a road line exists, direction and distance decide. A ride is sent to the Live service, which leaves out bad positions, joins rides on the same road into one better line, and gives the lines to the phones with the hole map. The button that records a ride comes with the staff tools of step 3. |
| Flyovers | A danger marked as near another road level warns only when the ride matches a saved road line. Otherwise the app stays silent (REQ-070, 071). |
| Night | Calculated on the phone from the time and place of the sun, so it works offline. |
| Rain, fog, dust and power cuts | The team switches them on for Dhaka in the dashboard, with an end time. No weather company is used yet. |
| Visits | Dashboard entries always show "not visited". Proof of a visit needs a live photo, so REQ-046 is finished with uploads in step 3. |
| Starting by itself | On Android, when the phone notices a vehicle ride and the rider allowed location all the time. On iPhone, when the phone reports a large move. An iPhone app closed by the user's swipe isn't started again by the system, and the app says so. |
| Android version | The app is built for Android 16 rules (level 36) and runs on Android 17. Built for level 37, a ride that started by itself could not speak, because Android 17 [silences](https://developer.android.com/about/versions/17/changes/bg-audio) apps that nobody opened. Google Play will ask for level 37 later. Before then, a spoken warning needs another way for such rides. |
| Rides on iPhone | Rides start by themselves only with the location right "Always". The iPhone then wakes the app after about 500 metres, and not after the app was closed by a swipe. |
| Calls on iPhone | An iPhone may refuse other sound during a call. The warning is then a vibration. |
| iPhone vibration | An iPhone in a pocket has one fixed vibration, so the levels differ by number: three, two or one. |
| Counts from rides | After a ride the app sends only numbers, and only from riders who said yes. The report has no place, time or account, and a number of its own so that it counts once. A ride failed when a warning reached nobody, the phone stopped the app, or half of it had no warnings. The team gets an alert when over a fifth of the rides of an hour failed. Wrong and missed warnings are counted when riders can report them. |
| Test places | Real places of the test route stay out of the repository. Tests use invented places. |

## How the warning is decided

The whole decision runs on the phone, in shared code without any screen or network. The same input always gives the same answer, so every ride can be replayed as a test.

1. **Position.** A Kalman filter joins GPS place, speed and direction, and says how sure it is.
2. **Road.** The path of the last seconds is compared with the saved road lines and the direction of each danger.
3. **Distance.** Two distances are calculated, and the longer one is used: the admin's distance for the speed and condition, and the distance needed to slow down gently.
4. **Choice.** Close dangers are joined, the most serious comes first, and each one warns once.
5. **Signal.** Voice, text, vibration or a short beep, or silence when it is too late.

The gentle distance is `v × t + (v² − u²) ÷ 2a`, where `v` is the speed, `u` the wanted speed at the hole, `t` the time to hear and react, and `a` a gentle slowing. Each value is a setting with safe limits. Twice the phone's own GPS error and the time until its next check are added, so the warning comes at the chosen distance or a little before it, never after.

## Tasks 1 to 10: the Live service

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 1 | This plan, and the check of the map terms | REQ-431, 432 | Links and requirement numbers are valid | Every open choice has a default |
| 2 | Live service with its own database, settings, health, image, backup and monitoring | REQ-424, 145, 146 | Database missing, Kafka off, stopped while others run | The service starts everywhere with no change to Accounts |
| 3 | Rights shared from Accounts to other services | REQ-103, 104 | Role taken while signed in, events in the wrong order or twice, service that starts late, blocked staff | A taken right stops working in the Live service |
| 4 | Records of actions from other services | REQ-106, 183 | Accounts off then on, same record twice, failed action | The audit page shows actions from both services |
| 5 | Danger types as data, with an admin switch | REQ-010, 012, 013, 018, 020, 022, 024, 025, 027 to 038 | Unknown type, type without a text, serious type can't be muted, wording with a side or a group is refused | A type is switched off without new code |
| 6 | Danger with place, direction, road kind, level and size | REQ-004, 005, 018, 071, 074 | Edge of the area, direction across north, both directions, size without depth | A wrong danger can't be saved |
| 7 | Serious size set by admin | REQ-018, 019 | Exactly the limit, sharp edge, limit changed later, level chosen by hand | A new limit changes which holes warn |
| 8 | Add and change dangers, inside Dhaka only | REQ-042, 043, 045, 047, 066, 423 | No right, outside the area, same request twice, two people editing | A saved hole is live at once and shows "not visited" |
| 9 | History, move, merge, split and undo | REQ-056, 244 | Undo twice, merge different types, split into one, undo after a later change | Every change shows and can be undone |
| 10 | Repair, temporary filling, end times and rechecks | REQ-023, 026, 032, 034, 054 | End time while offline, confirmed again, manhole without a visit, filling washed out | Blocks end alone and holes never do |

## Tasks 11 to 20: dashboard and delivery

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 11 | Saved areas for phones, with only the changes after the first time | REQ-066, 095, 096 | Danger on an area's edge, removed danger, very old copy, nothing changed | A phone with an old copy ends with the same data as a new one |
| 12 | Changes reach open apps within a minute | REQ-095, 147 | Type switched off, server restart, many phones at the same moment | A switched-off type is gone within a minute |
| 13 | Conditions for Dhaka, with an end time | REQ-003, 078 | Two conditions together, end time passes offline | Rain makes warnings earlier, and then ends by itself |
| 14 | Water over a known hole | REQ-020, 021 | Water beside a hole, water ends, hole repaired under water | The stronger warning comes and goes with the water |
| 15 | Hole map page | REQ-100, 432, 423 | No holes, thousands of holes, keyboard only, map off | Staff find a hole on the map and in the list |
| 16 | Add and change a hole from the page | REQ-423, 045 | Pin moved, direction set by keyboard, lost connection, no right | A hole added in the browser is live |
| 17 | History, undo, merge and split on the page | REQ-056, 244 | Someone else changed it meanwhile, undo refused | A wrong merge is undone in the browser |
| 18 | Danger types and conditions on the page | REQ-010, 078, 147 | Switch off by mistake, reason missing | One switch stops a type for everyone |
| 19 | Recheck list | REQ-023, 026, 032 | Nothing due, two people open the same item | Construction asks again after 2 days |
| 20 | Whole-system check of the hole map | REQ-104, 424 | Many phones loading at once, Live service off, backup restored | Accounts keeps working when Live is off |

## Tasks 21 to 30: the decision on the phone

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 21 | Saved areas on the phone, nearest first | REQ-092, 095, 096, 098, 099 | Internet cut halfway, damaged file, full phone, area not saved | The old data works until the new data is complete |
| 22 | Distances, directions and road lines | REQ-005, 074 | Across north, very short line, sharp bend, same point twice | Results match known values within 0.1 m |
| 23 | Position filter | REQ-069, 075 | Jumps between buildings, missing points, standing still, clock going back | A jumping position pauses warnings and a steady one returns them |
| 24 | Road and side matching | REQ-005, 070 to 074 | Opposite side, service lane, below a flyover, U-turn, wrong-side riding | Each case warns or stays silent as written |
| 25 | Warning distance | REQ-001 to 003, 078 | Each speed and condition, sunrise and sunset, very slow, very fast | The gentle slowing is possible at 40 and 50 km/h |
| 26 | Choice of warning | REQ-006 to 008, 012, 014, 016, 076, 232 | Three holes in 5 m, hole 20 m ahead, ten minutes in a jam, two dangers together | One danger gives exactly one warning |
| 27 | Ride replay with invented rides | REQ-017, 065, 068, 093, 422 | Test case 1, each condition, online and offline | Missed and false warnings are counted for every 100 km |
| 28 | Start, stop and frozen settings of a ride | REQ-138, 147, 237 | Setting changed while riding, emergency stop while riding, long red light, app closed by the phone | New settings wait, and the emergency stop doesn't |
| 29 | Road lines learned from staff rides | REQ-060, 071, 074 | Ride with bad GPS, two rides on one road, ramp to a flyover | A line learned from rides separates two parallel roads |
| 30 | Wording check of every warning | REQ-004, 013, 025, 027 | A side, a group, a hard command, a missing text | A wrong text stops the build |

## Tasks 31 to 40: signals and both apps

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 31 | Android ride service in the background | REQ-015, 138, 139, 348 | Location taken away during a ride, phone restarted, screen locked | A locked phone keeps getting positions |
| 32 | Android voice, beep and vibration | REQ-008, 009, 077, 233, 235, 236 | Call, music, no voice installed, no vibrator, Bluetooth lost | The warning is heard over music, which then returns |
| 33 | iPhone ride in the background | REQ-015, 107, 138 | Same cases as Android, app closed by a swipe | A locked iPhone keeps getting positions |
| 34 | iPhone voice, beep and vibration | REQ-008, 009, 077, 233, 235, 236 | Same cases as Android | Both apps give the same signals |
| 35 | Choice of signals and types | REQ-009, 011, 012 | Everything off, serious type, choice kept after an update | A muted type stays silent on one phone only |
| 36 | Check before the ride, with a test button | REQ-139, 140, 234, 240 | Silent mode, Bluetooth, battery saving, no location right | A phone that can't warn says so first |
| 37 | Signals when warnings pause and return | REQ-098, 231 | GPS off and on, tunnel, area not saved | One signal for the stop and one for the return |
| 38 | Hole map in the apps, and what needs internet | REQ-094, 099, 122, 432 | Offline, no holes, moving phone | Nothing looks broken without internet |
| 39 | Counts of warnings and pauses for the team | REQ-139, 146, 149, 236 | Offline ride, consent withdrawn, counts sent twice | An alert comes when warnings fail on many phones, and no route is sent |
| 40 | Finish check with both apps | REQ-001, 009, 015, 093, 423 | Whole journey from a pin in the dashboard to a warning, online and offline | At least 9 of 10 saved holes warn 100 m or more ahead in replayed rides |

## Exit check

- [ ] A hole added in the dashboard warns on a test phone.
- [x] Replayed rides pass for each condition, online and offline.
- [x] A switched-off type stops within a minute.
- [ ] The owner rides the test route, and at least 9 of 10 saved holes warn 100 m or more ahead, with the phone in a pocket and offline.
- [ ] The tester checks each requirement and the owner approves it before it is marked Developed.

The open points need real phones, and the last ones real roads, so they wait for a safe ride. Until then, the server and both apps are tested with the same sample answers, so a hole from the dashboard is known to reach the voice of the phone.

Each task is done as in [step 1](foundation.md#how-each-task-is-done).
