# Road problem types

[All requirement areas](README.md)

## REQ-018: Hole levels: ignorable, serious, repaired, under water

**Status:** In development · **Agreed:** Decided

Not every hole in Dhaka is dangerous, so only the dangerous ones warn. The team decides which ones while collecting holes and while testing the model. Ignorable holes are saved without a warning. A hole can move between levels.

**Example:** A shallow dip is saved as ignorable, so nobody is warned. After a week of rain it is deep, and the team changes it to serious. Now riders are warned.

**How to check:** Each level can be set, and only the right ones warn.

## REQ-019: Serious hole size set by admin

**Status:** In development · **Agreed:** Decided

Riders can't change it. Suggested start: 5 cm deep or more, or any sharp edge.

**Example:** The admin sets serious to 5 cm deep. Later the team learns that 4 cm holes also cause falls, so the admin changes it to 4 cm without a new app version.

**How to check:** Changing the size changes which holes warn as serious.

## REQ-020: Road covered with water

**Status:** In development · **Agreed:** Decided

Its own warning, not called a pothole.

**Example:** Heavy rain floods the road at Place C. Karim hears "Road covered with water", because nobody can see what is under it.

**How to check:** A water report shows "Road covered with water".

## REQ-021: Stronger warning for a known hole under water

**Status:** In development · **Agreed:** Default, no change asked

When water is reported where a hole is already saved.

**Example:** A deep hole is already saved at Place B. Rain now covers it, and riders see only flat water. The app gives a stronger warning than for water alone.

**How to check:** Water plus a saved hole gives the stronger warning.

## REQ-022: Road under construction

**Status:** In development · **Agreed:** Decided

Its own type, not called a hole. Includes digging by WASA, gas, electricity or internet companies.

**Example:** WASA digs up half the road at Place A. Karim hears "Construction ahead", not "Pothole ahead".

**How to check:** A construction report shows "Construction ahead".

## REQ-023: Recheck construction every 2 days

**Status:** In development · **Agreed:** Decided

Configurable.

**Example:** Digging was reported on Sunday. On Tuesday the app asks the team, "Is this still here?" The work is finished, so they close it.

**How to check:** A construction item asks for a recheck after 2 days.

## REQ-024: Temporary road block

**Status:** In development · **Agreed:** Decided

Strikes, police, events or other reasons.

**Example:** A protest closes the road at Place E. A rider reports it, and others are warned before they reach it.

**How to check:** A blockage can be reported and warned about.

## REQ-025: Neutral wording for road blocks

**Status:** In development · **Agreed:** Suggested, then approved

Says only "Road blocked ahead", never who is blocking it.

**Example:** A police check blocks the road. The app says only "Road blocked ahead". It doesn't mention police.

**How to check:** No text names police, strikers or a group.

## REQ-026: Road blocks expire by themselves

**Status:** In development · **Agreed:** Suggested, then approved

Default 30 to 60 minutes unless confirmed again. Works offline too.

**Example:** A block is reported at 5:00 pm. Nobody confirms it again, so by 6:00 pm it is gone, even on a phone with no internet.

**How to check:** An unconfirmed block disappears on time with the internet off.

## REQ-027: Rail crossing as a separate type

**Status:** In development · **Agreed:** Decided

Always warns, says to look both ways, and never says the track is clear.

**Example:** Karim comes near a rail crossing. He hears "Rail crossing ahead, look both ways". The app never says that no train is coming.

**How to check:** A rail crossing can be saved, shown and warned about as its own type.

## REQ-028: Speed breaker as a separate type

**Status:** In development · **Agreed:** Decided

Warns, especially when unmarked. Not counted as a pothole.

**Example:** An unpainted speed breaker near a school is hard to see at night. Karim hears "Speed breaker ahead". It is not counted as a pothole.

**How to check:** A speed breaker can be saved, shown and warned about as its own type.

## REQ-029: Metal bridge joint as a separate type

**Status:** In development · **Agreed:** Decided

Separate type.

**Example:** A metal joint on a small bridge is slippery when wet. It is saved as "metal bridge joint", so riders get the right warning.

**How to check:** A metal bridge joint can be saved, shown and warned about as its own type.

## REQ-030: Loose sand as a separate type

**Status:** In development · **Agreed:** Decided

Separate type.

**Example:** A truck drops sand on a bend. A rider reports "loose sand", and others slow down before the bend.

**How to check:** A loose sand can be saved, shown and warned about as its own type.

## REQ-031: Bricks on the road as a separate type

**Status:** In development · **Agreed:** Decided

Separate type.

**Example:** Bricks are left on the road after building work. They are saved as "bricks on the road" and closed when the team sees they are gone.

**How to check:** A bricks on the road can be saved, shown and warned about as its own type.

## REQ-032: Missing manhole cover or open drain

**Status:** In development · **Agreed:** Default, no change asked

Highest danger. Stays active until someone visits.

**Example:** A manhole cover is stolen at night. The warning stays on for days until a team member goes there and sees a new cover.

**How to check:** It can't be cleared without a visit.

## REQ-033: Broken edge and bad patch as separate types

**Status:** In development · **Agreed:** Default, no change asked

The government highways manual also separates a broken edge from a pothole.

**Example:** The side of the road has crumbled near Place D. The team labels it "broken edge", not "pothole", so the model learns the difference.

**How to check:** Both can be labelled and saved separately.

## REQ-034: Brick or sand filling keeps the hole active

**Status:** In development · **Agreed:** Default, no change asked

Rain can wash a temporary filling out.

**Example:** Workers fill a hole with bricks. The team marks "temporary filling" and the warning stays. Two days of rain wash the bricks out, and riders are still safe.

**How to check:** Marking "temporary filling" does not remove the hole.

## REQ-035: Other danger

**Status:** In development · **Agreed:** Suggested, then approved

For anything not in the list, such as oil or a fallen tree. The team can turn repeated ones into new types.

**Example:** A tree branch falls on the road, and no type fits. Karim reports "other danger". After ten similar reports, the team makes a new type for it.

**How to check:** An "other danger" report reaches the review queue.

## REQ-036: Slippery road warning

**Status:** In development · **Agreed:** Suggested, then approved

First rain, mud, oil, wet metal.

**Example:** The first rain mixes with oil on the road near a bus stop. Riders hear "Slippery road ahead" before they get there.

**How to check:** A slippery place can be saved and warned about.

## REQ-037: Crash-prone place warning

**Status:** In development · **Agreed:** Suggested, then approved

Places where crashes repeat.

**Example:** Four crashes happen at the same junction in two months. The team saves it as crash-prone, and riders are warned as they come near.

**How to check:** A crash-prone place can be saved and warned about.

## REQ-038: Too fast, heavy vehicle area, and wrong-way traffic warnings

**Status:** In development · **Agreed:** Suggested, then approved

Three extra warnings, plus helmet and rain reminders before the ride.

**Example:** Karim is doing 60 km/h towards a known danger and hears "Slow down, danger ahead". Before his next ride, the app reminds him about his helmet.

**How to check:** Each warning can be switched on and tested alone.
