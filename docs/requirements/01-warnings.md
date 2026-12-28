# Warnings

[All requirement areas](README.md)

## REQ-001: Warn 100 to 200 m before a hole

**Status:** Undeveloped · **Agreed:** Decided

The rider hears or feels the warning before they can see the hole.

**Example:** Karim rides at 40 km/h near Place C. A hole is saved 150 m ahead. He hears "Pothole ahead, slow down" long before he can see it.

**How to check:** On the test route, at least 9 of 10 saved holes give a warning 100 m or more ahead.

## REQ-002: Warn early enough to slow down gently

**Status:** Undeveloped · **Agreed:** Decided

This is the main safety rule for every warning.

**Example:** Karim is doing 50 km/h with a bus behind him. The warning comes early, so he eases off the throttle and rolls past the hole at about 20 km/h. He never brakes hard.

**How to check:** At 40 and 50 km/h, the rider can reach about 20 km/h before the hole without hard braking.

## REQ-003: Warning distance depends on speed and conditions

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Defaults: 100 m at 40 km/h, 150 m at 50 km/h, 200 m in rain, fog or at night. Admin can change each number.

**Example:** On a clear morning Karim does 40 km/h and is warned at 100 m. That night, in rain, the same hole warns him at 200 m.

**How to check:** Simulated rides at each speed and condition trigger at the set distance.

## REQ-004: Warn for the whole road width

**Status:** Undeveloped · **Agreed:** Decided

No left or right in the warning, because GPS can't tell a 10-inch path.

**Example:** The hole is on the left, but the phone can't know which part of the road Karim is on. It says "Pothole ahead", not "Pothole on the left".

**How to check:** No warning text mentions a side of the road.

## REQ-005: Warn only for the rider's side of the road

**Status:** Undeveloped · **Agreed:** Decided

No warnings for the opposite side. Admin can change this. Read as: all lanes going the rider's way, because GPS can't separate lanes.

**Example:** A hole is saved on one side of a divided road. Karim rides the other way, across the divider, and hears nothing.

**How to check:** Riding both ways past a one-side hole warns in one direction only.

## REQ-006: One warning per hole

**Status:** Undeveloped · **Agreed:** Decided

Default is one. After passing it, the app looks for the next hole. The number is configurable.

**Example:** Karim gets one warning for the hole at Place A. He passes it, and the app starts looking for the next hole. It doesn't repeat the old one.

**How to check:** Passing one hole gives exactly one warning. Changing the setting changes the count.

## REQ-007: Say when many holes are close together

**Status:** Undeveloped · **Agreed:** Decided

Holes within 5 m count as one place, and the rider is told there are probably several.

**Example:** Three holes sit within 5 m near Place B. Karim hears "Several potholes ahead" once, not three warnings.

**How to check:** Three holes within 5 m give one warning, such as "Several potholes ahead".

## REQ-008: Short beep for quick repeat holes

**Status:** Undeveloped · **Agreed:** Suggested, then approved

When the next hole comes too soon for speech, use a short beep instead of voice.

**Example:** At 50 km/h Karim hears a voice warning. The next hole is only 20 m later, about 1.4 seconds away, so he gets a short beep instead of another sentence.

**How to check:** Holes 20 m apart at 50 km/h give one voice warning, then beeps.

## REQ-009: Choose voice, text or vibration, with voice as default

**Status:** Undeveloped · **Agreed:** Decided

Configurable by the rider: voice, text, vibration or several together. Voice is on by default. The phone may be in a pocket or bag, on a bike or in a car.

**Example:** Salma never opens the settings, so she hears a voice warning. Karim picks vibration only, and Nila picks voice and text together.

**How to check:** A new user gets voice. Each option works alone and together, also with the phone in a pocket and in a bag.

## REQ-010: Many warning types, switched on or off by admin

**Status:** Undeveloped · **Agreed:** Decided

For example 15 types. Admin chooses which ones the system shows.

**Example:** The team finds that "loose sand" warnings are often wrong. The admin switches that type off, and no rider hears it until it is fixed.

**How to check:** Switching a type off stops it for all riders.

## REQ-011: Riders choose which warnings they want

**Status:** Undeveloped · **Agreed:** Decided

A rider can ignore some types for themselves.

**Example:** Karim knows every speed breaker on his way to work, so he turns that warning off. Nila still gets it on her phone.

**How to check:** A type muted by one rider still reaches others.

## REQ-012: Serious dangers can't be muted

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Riders can mute minor types only.

**Example:** Karim turns off speed breaker warnings. When he looks for "missing manhole cover", there is no off switch, because it could kill him.

**How to check:** No mute option is shown for types marked serious.

## REQ-013: Calm wording

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Says "Pothole ahead, slow down". Never says swerve, brake hard, move left or move right.

**Example:** A hole is ahead and a CNG is beside Karim. The app says "Pothole ahead, slow down". If it said "move right", he could hit the CNG.

**How to check:** Every warning text is reviewed against this rule.

## REQ-014: No sudden voice when it is too late

**Status:** Undeveloped · **Agreed:** Suggested, then approved

If the hole is 1 to 2 seconds away, stay silent or give one short vibration. Testing decides which.

**Example:** Karim turns out of a lane and a hole is 20 m away. A loud voice now could startle him, so the app doesn't speak.

**How to check:** A hole that appears 20 m ahead never triggers speech.

## REQ-015: Works with the phone in a pocket or bag

**Status:** Undeveloped · **Agreed:** Decided

The screen can be locked. Vibration may not be felt in a bag, so sound is needed there.

**Example:** Karim locks his phone and puts it in his jeans pocket. Twenty minutes later it still vibrates before a hole. In his bag, he hears the sound instead.

**How to check:** Locked phone in pocket and in bag: every test warning is triggered and noticed.

## REQ-016: No warning when the system is unsure

**Status:** Undeveloped · **Agreed:** Decided

Unclear holes are saved as "possible hole" and never warn riders.

**Example:** The model sees a dark patch near Place D. It could be a hole or a shadow. Riders hear nothing, and the picture is saved as a "possible hole".

**How to check:** An item below the accepted accuracy produces no warning.

## REQ-017: A sudden small hole beside traffic is test case 1

**Status:** Undeveloped · **Agreed:** Suggested, then approved

A smooth road, a sudden small hole and a CNG beside the rider.

**Example:** Karim is on a smooth road when a small hole appears with a CNG beside him. The tester replays this ride, and it passes only if the warning comes early enough to slow down gently.

**How to check:** The replayed scenario warns early enough to slow down gently.

## REQ-231: Tell the rider when warnings stop

**Status:** Undeveloped · **Agreed:** Suggested, then approved

One short signal if GPS or warnings stop during a ride, and another when they return. Silence must not feel like a safe road.

**Example:** Karim's GPS stops near Place B. He hears "Warnings paused", so he knows to watch the road himself.

**How to check:** Turning GPS off in a test ride gives one signal, and turning it on gives another.

## REQ-232: The most serious danger is announced first

**Status:** Undeveloped · **Agreed:** Suggested, then approved

For two dangers close together.

**Example:** A deep hole and a speed breaker are 20 m apart. Karim hears about the deep hole first.

**How to check:** With a serious hole and a speed breaker close together, the hole is announced first.

## REQ-233: Warnings are heard over calls, music and maps

**Status:** Undeveloped · **Agreed:** Suggested, then approved

**Example:** Karim is listening to music. It gets quiet for a moment, he hears "Pothole ahead", and the music returns.

**How to check:** A warning is heard during a call, during music and during map directions.

## REQ-234: Warnings work in silent mode and with Bluetooth helmets

**Status:** Undeveloped · **Agreed:** Suggested, then approved

If they can't work, the app says so before the ride.

**Example:** Nila's phone is on silent. Before she starts, the app tells her that she will feel vibration but hear no voice.

**How to check:** Each phone mode and a Bluetooth helmet are tested. A mode that blocks warnings shows a message before the ride.

## REQ-235: A different vibration for each danger level

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Also helps riders who can't hear well.

**Example:** Jamal doesn't hear well. Three long vibrations tell him that a serious hole is ahead.

**How to check:** In a blind test, riders can tell the levels apart.

## REQ-236: Limit on warning delay

**Status:** Undeveloped · **Agreed:** Suggested, then approved

From detecting a danger to warning about it. For example 1 second, configurable.

**Example:** At 50 km/h Karim travels about 14 m every second. A late warning would waste the distance he needs to slow down.

**How to check:** The delay is measured on each test phone and stays under the limit.

## REQ-237: No changes during a ride

**Status:** Undeveloped · **Agreed:** Suggested, then approved

App updates and new settings wait until the bike stops. New holes and blocks still arrive, and admin's emergency stop (REQ-147) still works at once.

**Example:** The team changes the warning distance while Karim is riding. His app uses the new distance after he parks.

**How to check:** A setting changed during a test ride takes effect only after the bike stops.

## REQ-422: Keep false alarms very low

**Status:** Undeveloped · **Agreed:** Decided

For holes, other dangers and vehicles. Too many false alarms make riders ignore the real ones. Works with REQ-016 and REQ-084. Suggested way: count false alarms for every 100 km, with a limit set by admin. A warning type that passes the limit goes to the team at once.

**Example:** A dark shadow near Place D looks like a hole. The app isn't sure, so Karim hears nothing. The place goes to Sadia for a check.

**How to check:** On test rides with known roads, false alarms for every 100 km stay under the limit, counted separately for day, night, rain and fog. Missed holes are shown beside them.
