# Bike tracker

[All requirement areas](README.md)

## REQ-521: See where my parked bike is now

**Status:** Undeveloped · **Agreed:** Decided

A tracker device on the bike sends its place to the app. The bike's owner sees the bike's real place on the map, the time of the last signal and a way to walk there. An old place is never shown as live. Without a device, the saved Parking place still works (REQ-252).

**Example:** Karim parks near a market and comes back an hour later. The bike is not where he left it. The app shows it one street away, seen 2 minutes ago.

**How to check:** With the phone somewhere else, move a bike that has a tracker. The app shows the new place. When the tracker is offline, the app shows the last place with its time, not as live.

## REQ-522: Connect a tracker that the bike's owner bought

**Status:** Undeveloped · **Agreed:** Decided

The bike's owner buys a tracker and adds it to a bike in the app. Suggested way: enter or scan the device number, then prove with a check on the device that it is theirs. One tracker belongs to one account at a time. A 4G tracker is better, because 2G is planned to end. No device is bought or tested yet.

**Example:** Nila buys a tracker, puts it on her bike and adds it in the app. Her bike appears on the map after the first signal.

**How to check:** A supported tracker appears on the map after its first signal. A second account can't add the same tracker.

## REQ-523: Bike tracking is inside our app, not a separate app

**Status:** Undeveloped · **Agreed:** Decided

People use one app for rides, warnings and their bike. Suggested way: the open-source server Traccar (Apache 2.0 licence) receives the device signals and passes them to Kafka, and our own service saves and shows them. Users never see Traccar. The feature stays off for the public until the tracking licence is settled. The owner handles the licence. Agents build the switch.

**Example:** Karim uses one app for his rides, his warnings and his bike. He never needs to open the tracker maker's own app.

**How to check:** The bike's place comes through our own server. Replacing Traccar changes only the part that receives signals. With the switch off, users don't see the feature.

## REQ-524: High alert at once when the parked bike moves

**Status:** Undeveloped · **Agreed:** Decided

When the parked bike moves, even by one foot, the app shows a high alert at once. Suggested way: the owner turns on "Parked". The tracker's own motion sensor notices the first small movement, because GPS can be wrong by several metres. GPS then shows where the bike goes. A bump also sets it off, so the alert says "Your bike was moved or touched". How sensitive it is stays a setting. A GPS mistake alone never starts an alert. Known limit: the sensor notices a jolt or a tilt, not a distance. A very slow, smooth push may be missed, and a passing truck may set it off, so it is tuned on the real bike. Device to test first: Teltonika FMC920 (4G), not bought or tested yet.

**Example:** At 2 in the night someone pushes Jamal's bike one foot. His phone shows a high alert at once: "Your bike was moved or touched". The map then shows where the bike goes.

**How to check:** Pushing a parked test bike by one foot (30 cm) shows the high alert at once, and the delay is measured. A whole night standing still gives no alert.

## REQ-525: Notice for a low bike battery or a lost signal

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The app tells the owner when the tracker's power is cut or low, or when it has been silent for longer than a set time. The tracker rests while the bike is parked, to save the bike's battery.

**Example:** Karim doesn't ride for a week. The app tells him that the battery is getting low.

**How to check:** Unplugging the tracker gives a notice, and so does removing its SIM card.

## REQ-526: The bike's place is private

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Only the bike's owner sees it. The bike's owner can share it for a set time and stop at any moment. Staff need a reason to open it, and every look is recorded. Old places are deleted after a set number of days. The tracker's first password must be changed before use.

**Example:** Nila shares her bike's place with her brother for one hour. After that, he can't see it.

**How to check:** Another account sees nothing, and an ended share shows nothing. A tracker with its first password can't be used.

## REQ-527: Help when a bike is stolen

**Status:** Undeveloped · **Agreed:** Suggested, then approved

One tap marks the bike as stolen, keeps its route from that moment and makes a page to show the police. The app tells the owner not to follow the thief.

**Example:** Jamal's bike is stolen. He marks it in the app and shows the police its places and times.

**How to check:** The page has the bike's details, places and times. The route isn't deleted while the case is open.

## REQ-528: The app never stops the engine

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Some trackers can stop the engine from far away. Our app doesn't offer this, because stopping a moving bike can cause a crash.

**Example:** Someone gets into Karim's account. They still can't stop his bike on the road.

**How to check:** No screen and no server request can send a stop command to the engine.

## REQ-544: A Bangladesh map of the districts and thanas I have visited

**Status:** Undeveloped · **Agreed:** Decided

With the help of the tracker device, the rider sees how many districts and thanas they have ridden in. Each visited district and thana is coloured on a map of Bangladesh. The map also shows their most visited places. Suggested way: the count shows as "5 of 64 districts", and a tap on a district opens its thanas with the number of visits. Rides recorded by the phone count too, so it also works without a tracker, and a ride seen by both counts once. A thana counts only after a real stay or ride inside it, so a wrong GPS point at a border colours nothing. Only the rider sees this map, and can turn it off or delete it. The app keeps the visit counts after the exact old places are deleted (REQ-526). A visit counts after 1 km ridden or 5 minutes inside, both settings. The map stays off until the rider turns it on, and can be shared as a picture. The borders come from geoBoundaries (licence CC BY 3.0 IGO, with credit on the page): 64 districts and 544 thanas, city thanas included. A limit for now: the borders follow a list of 2015, so newer thanas are missing until an admin brings in a newer file.

**Example:** Karim rides to Sylhet for the weekend. That evening the district and two of its thanas are coloured on his map, and it says 5 of 64 districts.

**How to check:** A test ride through two districts colours both and the right thanas, and the counts go up by one. A single wrong GPS point across a border colours nothing. The same ride from the tracker and the phone counts once. After deleting, the map is empty.

## REQ-545: A page that shows where I ride most

**Status:** Undeveloped · **Agreed:** Decided

A separate page shows the places where the rider rides most. The more they ride there, the stronger the colour. Suggested way: one colour from light to strong, with a list of the top places beside it, and a choice of this month, this year or all time. It uses the same rides as REQ-544. Only the rider sees it, and can turn it off or delete it. The exact start and end of rides are not marked, so the page doesn't show where someone lives. The colour means the number of rides, not minutes, so a traffic jam doesn't look like a favourite place. The page stays off until the rider turns it on, and can't be shared from the app.

**Example:** Nila opens the page and sees that the road to her office has the strongest colour. A road she used once is very light.

**How to check:** After ten test rides on one road and one on another, the first road has the stronger colour and is higher in the list. Changing the time changes both. Another account can't open the page.
