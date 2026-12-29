# Step 3a: earlier warnings in the rider's own lane

These ten tasks change the warning rules of [step 2](hole-map.md), as the owner decided on 29 December 2026: warnings come 200 to 400 m ahead, also at 50 to 60 km/h, never for the opposite side, and only for the rider's own lane.

## Defaults

| Topic | Default |
| --- | --- |
| Distance | 200 m at 40 km/h and slower, 300 m at 50, 400 m at 60, and 400 m at night or in rain, fog, dust or a power cut. Every number is a setting. |
| Price of a longer distance | At 400 m the app looks past the next crossing. Without a road line it can't know that the rider will turn there, so it warns. In 100 km of invented city rides, wrong warnings grew from at most 1 by day to 6 at night, all for holes on a road that crosses ahead. |
| Lane of a danger | Left, middle or right, seen in the direction of travel. It may stay unknown, and an unknown lane warns the whole side of the road. It needs a direction, because a danger for both directions has no left. |
| Lanes of a road | Staff say on the road page how many lanes a ridden stretch has and which lane they kept to. The road line is then moved to the middle of its lanes. |
| Lane of the rider | The phone compares its place with the road line and works out how likely each lane is. The likelihood uses the phone's own error and the error of the line, which gets smaller with every ride that said its lane. |
| Hiding other lanes | A danger is silent only when the phone is surer than a set share that the rider isn't in its lane. In every other case it warns. The share is a setting. |
| Unclear lane | The app warns for the whole side of the road. A missed hole is worse than an extra warning. Admins can switch this off, and then the most likely lane decides. This is a suggestion that waits for the owner. |
| Words | A warning still names no side and no lane, because a rider could swerve (REQ-004). |
| What to expect | A lane is about 3 m wide and phone GPS is often wrong by 5 m or more. Most phones will therefore be unsure on most roads. Test rides measure how often the lane is right. |

## How a lane is found

The line lies in the middle of the road's lanes. The rider's distance to the right of the line is `x`, and its error is `e = √(phone error² + line error² ÷ rides)`. The middle of lane `i` of `n`, counted from the left, is `(i − (n − 1) ÷ 2) × width`. The chance of a lane is the part of a normal curve with middle `x` and spread `e` that lies inside that lane, compared with all lanes of the road. If less than half of the curve lies on the road, the lane is unknown.

## Tasks

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 1 | Warning distances from 200 to 400 m | REQ-001, 002, 003 | Each speed, between speeds, night, very fast, settings at their limits | A ride at 40, 50 and 60 km/h is warned at 200, 300 and 400 m |
| 2 | Lane of a danger | REQ-004 | Unknown lane, lane without direction, joined reports that disagree, old saved dangers | The lane reaches the phone's copy of the map |
| 3 | Choose the lane on the dashboard | REQ-004 | New, change, review, history, both directions | A reviewer can set, change and clear the lane |
| 4 | Lanes of a road line | REQ-004 | Ride without lanes, part of a line, other number of lanes, lane outside the road | A ride in any lane gives the same middle line |
| 5 | Say the lanes of a recorded stretch | REQ-004 | No lanes, one lane, lane cleared when the number changes | Staff teach a line with lanes from the road page |
| 6 | The phone finds its lane | REQ-004, 005, 479 | Unsure phone, no line, wrong way, one lane, switched off, lane change | A sure phone is silent for another lane, an unsure phone warns |
| 7 | Replayed rides with lanes | REQ-004, 479 | Good and poor GPS, lane changes near a hole | No hole on the rider's side is missed while the lane is unclear |
| 8 | The map while riding | REQ-004, 005, 138 | Before, during and after a ride, opposite side, other lane | A ride shows only what can warn, and a new user has warnings on |
| 9 | Note every warning and every silent pass | REQ-481 | Each reason, a ride that ends early, storage full | Each passed danger has one result with a reason |
| 10 | Measure the lane on recorded rides | REQ-004 | Right, wrong and unsure, no line, no lane told | The road page shows how often the lane was right |

## Exit check

- [x] Replayed rides at 40, 50 and 60 km/h, by day and by night, are warned at the set distance.
- [x] With an unclear lane, no hole on the rider's side is missed.
- [x] With a clear lane, a hole in another lane is silent until the rider moves there.
- [x] The share of right lanes is shown after a recorded ride.

All of this was checked with invented rides, never on a real phone or road.

## What the replays show

| Position error of the phone | Holes in another lane | Holes missed in the rider's lane |
| --- | --- | --- |
| 3, 5 and 10 m, as usual on phones | All of them still warn | None |
| 0.4 m, in the left or right of three lanes | 38 or 39 of 40 stay silent | None |
| 0.4 m, in the middle lane | All of them still warn, because both neighbours are too near | None |

If the most likely lane is trusted instead, a position that is shifted by 4 m for a long time made the app miss 5 of 20 holes in the rider's own lane. That is why the switch for it starts in the safe position.

After a moment of doubt a phone keeps the lane it was sure of for 3 seconds, unless another lane becomes likely. The road page shows, for every recorded ride that told its lane, how often a phone would have been sure and right.
