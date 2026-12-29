# Dhaka roads and conditions

[All requirement areas](README.md)

## REQ-065: Works day, night, morning, evening, in rain and in fog

**Status:** In development · **Agreed:** Decided

Each condition is tested and scored separately.

**Example:** The same hole at Place D warns Karim on a sunny noon, at midnight, in heavy rain and in winter fog. Each has its own test score.

**How to check:** A separate result exists for each condition.

## REQ-066: Dhaka roads only

**Status:** In development · **Agreed:** Decided

The first area for the app.

**Example:** Karim rides to Chattogram on holiday. The app has no roads saved there, because it covers only Dhaka for now.

**How to check:** The saved map covers Dhaka.

## REQ-067: First test route

**Status:** Undeveloped · **Agreed:** Decided

One fixed city route of mixed roads, partly under a metro line.

**Example:** Every test ride starts and ends at the same two points, so results can be compared.

**How to check:** The full route is recorded and tested.

## REQ-068: Test the five worst places first

**Status:** In development · **Agreed:** Decided

Five places on the test route, called Place A to Place E here.

**Example:** The tester has one day only. He tests Places A to E before any other place.

**How to check:** Each place has its own test result.

## REQ-069: Measure GPS error under the metro line

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Before trusting warnings at the five places.

**Example:** At Place B the tester stands at a known point under the metro line. The phone says he is 18 m away, so the team knows how careful to be there.

**How to check:** Error in metres is recorded for each of the five places.

## REQ-070: Stay silent if the road level is unclear

**Status:** In development · **Agreed:** Default, no change asked

When a flyover, expressway or metro is above and the app can't tell which one the rider is on.

**Example:** Karim rides under a flyover. A hole is saved on top of it. The app can't tell which level he is on, so it says nothing about that hole.

**How to check:** Riding below a flyover gives no warning for a hole on top.

## REQ-071: Flyover and expressway support

**Status:** In development · **Agreed:** Suggested, then approved

The first test route doesn't use them.

**Example:** Nila rides up a flyover and is warned about a hole on it. Riders on the road below are not.

**How to check:** Holes on a flyover warn only riders on it.

## REQ-072: Cancel old warnings after a turn

**Status:** In development · **Agreed:** Default, no change asked

U-turns and side roads.

**Example:** A hole is 350 m ahead, but Karim turns into a side road. The app forgets that hole at once and looks at his new road.

**How to check:** After a turn, no warning comes for the old road.

## REQ-073: Riding on the wrong side

**Status:** In development · **Agreed:** Default, no change asked

Still warn about holes there, but never suggest that route.

**Example:** Karim rides a short way on the wrong side. The app still warns him about a hole there, but it never tells him to take that way.

**How to check:** A wrong-side test ride still gets hole warnings.

## REQ-074: Service lanes and narrow alleys are separate roads

**Status:** In development · **Agreed:** Default, no change asked

Includes goli.

**Example:** A hole is in the narrow lane beside the main road. Karim is on the main road, so he hears nothing. Jamal, in the lane, is warned.

**How to check:** A hole in a service lane doesn't warn main road riders.

## REQ-075: No warning while GPS is poor

**Status:** In development · **Agreed:** Default, no change asked

For example between tall buildings.

**Example:** Tall buildings make Karim's position jump around. The app waits. When the position is steady again, warnings return.

**How to check:** With poor GPS, warnings pause and then return.

## REQ-076: No repeated warnings in a traffic jam

**Status:** In development · **Agreed:** Default, no change asked

Start again when moving.

**Example:** Karim is stuck in traffic for ten minutes, 80 m before a hole. He is warned once, not every minute.

**How to check:** Ten minutes stopped near a hole gives no repeats.

## REQ-077: Strong vibration as well as sound

**Status:** Ready to test · **Agreed:** Default, no change asked

Because of horn noise. The rider's own choice still applies, and voice is the default (REQ-009).

**Example:** Horns are loud at Place B, so Karim turned on vibration as well as voice. He can't hear the voice, but the strong vibration in his pocket tells him.

**How to check:** Riders notice the warning in heavy traffic.

## REQ-078: Warn earlier in fog, dust and unlit streets

**Status:** In development · **Agreed:** Default, no change asked

Includes power cuts at night.

**Example:** A power cut makes the street dark. Karim sees less, so the app warns him at 400 m instead of 200 m.

**How to check:** The longer distance is used in each case.

## REQ-079: Low battery keeps warnings on

**Status:** In development · **Agreed:** Default, no change asked

Stop video first.

**Example:** Karim's battery is nearly empty while he films. The app stops the video but keeps warning him all the way home.

**How to check:** At low battery, video stops and warnings continue.
