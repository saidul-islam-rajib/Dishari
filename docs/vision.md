# Motive and problems

## Main motive

Make every trip in Bangladesh safer, more comfortable and more trustworthy, starting with motorbike riders in Dhaka.

The project began with one situation: a smooth road, a sudden small hole, and a CNG beside the rider. This is [test case 1](requirements/01-warnings.md). If the app can't warn early enough for a calm slowdown there, it has failed at its main job.

## Who it is for

| Person | What they need |
| --- | --- |
| Motorbike rider | To know about a danger early, without looking at the phone |
| Passenger | A fair price, a checked rider and a safe trip |
| Driver of a car or CNG | Fair pay, clear fees and the same road warnings |
| Review team | A simple way to check reports and correct the map |
| Admin | Control of settings, prices, roles and areas without changing code |

## Problems and answers

| Problem | How Dishari answers it | Requirements |
| --- | --- | --- |
| A rider sees a hole too late to slow down safely. | A warning 200 to 400 m ahead, based on speed and conditions. | REQ-001 to 003 |
| Looking at a phone while riding is dangerous and against the law. | Voice, sound and vibration that work from a pocket or bag. No touching while riding. | REQ-009, 015, 122 |
| Holes disappear under rainwater. | A flooded-road warning, and a stronger one where a hole was already saved. | REQ-020, 021 |
| Too many wrong warnings make people ignore the real ones. | No warning when the system is unsure, a false alarm limit and manual review. | REQ-016, 422, 428 |
| Holes appear, grow and get repaired. | Dated history, rider reports and a check before a repaired hole stops warning. | REQ-054, 056 |
| Internet is not always available. | Saved holes still warn, and everything updates when the connection returns. | REQ-092 to 096 |
| Dhaka also has rail crossings, unmarked speed breakers, open manholes and sudden road blocks. | A separate warning for each type of danger. | REQ-018 to 038 |
| Buses, trucks and bikes approach fast from the front or behind. | A warning when someone in that vehicle also uses the app. | REQ-114 to 117, 421 |
| After a crash, help can be slow to arrive and hard to direct. | 999 in one tap, the location in words, and alerts to emergency contacts. | REQ-196 to 201 |
| Ride prices, fees and cancellations can feel unfair. | One clear price, visible fees and a person who checks disputes. | REQ-212, 214, 287 |
| Passengers and riders need to trust each other. | Identity checks, trip sharing, two-way ratings and full chat history. | REQ-210, 216, 217, 365 |
| Reports, pictures and accounts can be misused. | Upload checks, limits, fair suspensions and staff logs. | REQ-169 to 188 |

## What makes it different

Road warnings and rides are in **one app** (REQ-195). Warnings run from the start to the end of every ride. The same trips can also help to find new dangers, when people agree to it.

## Principles

1. **Safety, privacy and security come first.** They win over speed, cost and features.
2. **Never cause a sudden reaction.** The app says "slow down". It never says swerve, brake hard, move left or move right.
3. **Be honest about limits.** Unclear means no danger warning. The app never says that a road or a rail track is clear.
4. **Nobody earns more by riding fast.** Rewards never depend on speed.
5. **Everything important is a setting.** Admin can change it without a new version of the app.

## Limits

- Road warnings start in Dhaka only.
- It uses phones and software, with no other hardware except maybe one GPS unit for adding holes.
- It can't find a hole that nobody has seen or recorded. Finding holes hidden by water or by a vehicle in front is out of scope for now.
- Live vehicle warnings work only when someone in that vehicle uses the app and has internet.
