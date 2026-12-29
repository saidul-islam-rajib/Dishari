# Reporting and approval

[All requirement areas](README.md)

## REQ-039: Three different riders add a hole automatically

**Status:** Ready to test · **Agreed:** Decided

The number 3 is configurable. Works this way when manual review is off. While review is on (REQ-428), the hole waits for the team first.

**Example:** Karim, Nila and Jamal hit the same hole on different days. Review is on, so the hole goes to Sadia after Jamal's report. When review is off, it goes live by itself.

**How to check:** With review off, the third different rider's report makes the hole live and the second does not. With review on, the third report sends it to the team.

## REQ-040: Same rider three times goes to team review

**Status:** Ready to test · **Agreed:** Decided

It is not added automatically. This replaces the earlier idea that it counts as 3.

**Example:** Karim passes the same hole on Monday, Tuesday and Wednesday. The third report goes to the review team, because all three came from one person.

**How to check:** Three reports from one phone create a review item and no warning.

## REQ-041: Count separate trips only

**Status:** Ready to test · **Agreed:** Suggested, then approved

Circling the same spot counts once.

**Example:** Karim circles a shop and passes the same hole three times in ten minutes. The app counts one report, not three.

**How to check:** Three passes in one trip count as one report.

## REQ-042: One report from the owner is enough

**Status:** In development · **Agreed:** Decided

No 3-rider rule and no fraud check.

**Example:** The owner sees a new hole at Place A and reports it once. It is live for all riders straight away.

**How to check:** One report from the owner's account makes the hole live.

## REQ-043: Team reports are added directly

**Status:** In development · **Agreed:** Decided

No fraud checks for the team.

**Example:** Sadia works for the review team. She adds a hole once, and it goes live without a fraud check.

**How to check:** One team report makes the hole live.

## REQ-044: Quick yes or no on the picture after the trip

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The owner confirms what the AI found on their own rides, after parking.

**Example:** The owner parks at home. The app shows five pictures from the trip and asks, "Is this a hole?" They tap yes four times and no for a shadow.

**How to check:** AI finds from a trip wait for the yes before warning anyone.

## REQ-045: Show whether a team member really visited

**Status:** In development · **Agreed:** Decided

Each team-added hole must show if the person was there or trusted a rider.

**Example:** Sadia adds one hole while standing beside it, and another because a rider phoned her. The first shows "visited" and the second "not visited".

**How to check:** A hole added from the office can't be marked "visited".

## REQ-046: Proof of a visit

**Status:** In development · **Agreed:** Suggested, then approved

Phone within about 20 m, live photo taken in the app, fake GPS blocked, and time, place and staff name locked.

**Example:** Sadia tries to mark a hole as visited from the office. The app sees she is 6 km away and refuses. At the road, she takes a live photo and it is accepted.

**How to check:** A gallery photo or a position 100 m away is refused as proof.

## REQ-047: Show how each hole was confirmed

**Status:** In development · **Agreed:** Suggested, then approved

Visited, rider confirmed, or approved from evidence.

**Example:** The owner opens three holes on the admin page. One says "Visited", one "Rider confirmed" and one "Approved from evidence", so it is clear how sure each one is.

**How to check:** Every live hole shows one of the three.

## REQ-048: Everyone can add video, pictures and manual reports

**Status:** Ready to test · **Agreed:** Decided

Open to all app users.

**Example:** Karim sends a video, Nila sends a picture, and Jamal only marks the place on the map. All three are accepted as reports.

**How to check:** An ordinary rider can send each kind.

## REQ-049: Other riders' reports are reviewed by the team

**Status:** Ready to test · **Agreed:** Decided

Applies until 3 different riders have reported the same hole. Until then it is a "possible hole" with no warning.

**Example:** Karim is the only person to report a hole. It waits in Sadia's queue and warns nobody until she approves it or two more riders report it.

**How to check:** A single rider's report appears in the review queue and warns nobody.

## REQ-050: Simple and accurate manual reporting

**Status:** Ready to test · **Agreed:** Decided

Few steps, correct place and authorised. Suggested: one large button, used only when stopped.

**Example:** Karim stops at the roadside, taps one big button, checks the place on the map and sends. It takes less than 15 seconds.

**How to check:** A new user reports a hole in under 15 seconds without help.

## REQ-051: Detect false reports

**Status:** Ready to test · **Agreed:** Decided

Catch riders who add a hole on a route they were not on.

**Example:** Someone wants to play a trick and adds a hole in one area while his phone has only been in another. The report is flagged and warns nobody.

**How to check:** A report for a road the phone did not travel is flagged.

## REQ-052: Fraud signals

**Status:** Ready to test · **Agreed:** Suggested, then approved

Fake GPS, impossible speed, repeated reports, new phones and phones that always travel together go to review. Each rider has a hidden trust score.

**Example:** Three new phones report the same hole, but they always travel together. It may be one person with three phones, so a human checks it.

**How to check:** Each signal in a test report sends it to review.

## REQ-053: Trusted riders

**Status:** Ready to test · **Agreed:** Suggested, then approved

Riders the owner picks need only one sighting. While manual review is on (REQ-428), the hole still waits for the team.

**Example:** Karim's last 50 reports were all correct. The owner makes him a trusted rider. When review is off, his next single report goes live at once.

**How to check:** With review off, a trusted rider's single report makes the hole live.

## REQ-054: Repaired holes stop warning after a check

**Status:** In development · **Agreed:** Suggested, then approved

A new photo or a visit removes the hole. "No bump felt" never removes it.

**Example:** Ten riders pass a hole and feel no bump, because they steered around it. It stays live. Sadia then takes a photo of the new surface, and it stops warning.

**How to check:** Ten passes with no bump leave the hole live. One confirmed photo removes it.

## REQ-055: Group phone reports of the same hole

**Status:** Ready to test · **Agreed:** Suggested, then approved

Same road and direction. Distance is configurable.

**Example:** Karim's phone places the hole 6 m north and Nila's places it 3 m south. The app sees the same road and direction, and joins them into one hole.

**How to check:** Reports of one hole from three phones become one hole, not three.

## REQ-056: Keep each hole's history

**Status:** Ready to test · **Agreed:** Default, no change asked

Dates when it appeared, grew, filled with water, was repaired and was last confirmed.

**Example:** A hole at Place C shows: found 3 January, bigger 10 January, under water 12 January, repaired 20 January. Sadia sees the whole history on one page.

**How to check:** A hole shows its dated changes.

## REQ-244: Team can move, merge or split holes

**Status:** In development · **Agreed:** Suggested, then approved

Each change is recorded and can be undone.

**Example:** Two pins mark the same hole. Sadia joins them, so Karim hears only one warning.

**How to check:** A moved, merged and split hole each show the change and can be undone.

## REQ-428: Manual review for every hole, with an on/off setting

**Status:** Ready to test · **Agreed:** Decided

On from the start. Admin can turn it off later, and then holes are added automatically. Suggested way: while it is on, holes from the model, from three riders (REQ-039) and from trusted riders (REQ-053) all wait for the team. A hole that staff add by hand was already checked by a person, so it goes live at once.

**Example:** Rafi's ride finds 12 holes. Sadia approves 10 and rejects 2 shadows, and only the 10 warn riders. Months later the model is very accurate, so the admin turns the review off.

**How to check:** With the setting on, a hole found by the model warns nobody until the team approves it. With the setting off, a sure hole goes live by itself, and an unsure one still waits for review.

## REQ-496: Report a danger by speaking

**Status:** Undeveloped · **Agreed:** New suggestion, not confirmed

Suggested by us, not decided. Grab and Waze have this. The rider says "Hole here" through a headset, without touching the phone (REQ-122). The report goes to the normal review. It stays switched off until the law for riders is checked.

**Example:** Karim passes a new hole and says "Hole here". The app saves the place. After the ride, he checks the report and sends it.

**How to check:** A spoken report saves the right place without a touch and goes to review. While the feature is off, the app doesn't listen.
