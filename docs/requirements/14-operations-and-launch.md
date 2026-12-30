# Operations and launch

[All requirement areas](README.md)

## REQ-137: First use screens

**Status:** In development · **Agreed:** Suggested, then approved

Explain consent, location permission and the app's limits.

**Example:** Nila installs the app. Before her first ride, she sees what it collects, why it needs her location and what it can't do.

**How to check:** A new user sees all three before the first ride.

## REQ-138: Start warnings automatically

**Status:** Ready to test · **Agreed:** Suggested, then approved

Every ride has warnings on by default, because warnings are the main purpose of the app. They begin when riding starts, so nobody forgets.

**Example:** Karim is late and forgets to open the app. When he starts riding, the warnings start by themselves.

**How to check:** Riding off with the app closed starts warnings.

## REQ-139: Battery target

**Status:** Ready to test · **Agreed:** Suggested, then approved

Such as under 10% an hour without video.

**Example:** Karim starts a one-hour ride with 60% battery and no video. When he arrives, he has more than 50% left.

**How to check:** A one-hour ride uses less than the target.

## REQ-140: Detect when the phone stops the app

**Status:** Ready to test · **Agreed:** Suggested, then approved

Many Android phones close background apps. Alert before the ride.

**Example:** Karim's phone closes apps to save battery. Before the ride, the app tells him, "Your phone may stop warnings", and shows how to fix it.

**How to check:** With battery saving on, the app alerts the rider first.

## REQ-141: Google Play and App Store rules

**Status:** Undeveloped · **Agreed:** Suggested, then approved

A clear reason for background location, and a privacy policy.

**Example:** The owner sends the app to Google Play and the App Store. The forms ask why it needs location when it is closed. The answers and the privacy policy are ready.

**How to check:** Google Play and Apple's App Store both accept the app.

## REQ-142: Riders see and delete their data

**Status:** In development · **Agreed:** Suggested, then approved

**Example:** Karim stops using the app. He opens his data, sees his trips and deletes them all.

**How to check:** A deletion request removes the rider's data.

## REQ-143: Riders download their data

**Status:** In development · **Agreed:** Suggested, then approved

**Example:** Nila taps "Download my data" and gets one file with her trips and reports.

**How to check:** The download holds all of the rider's data.

## REQ-144: Encryption and staff two-step login

**Status:** In development · **Agreed:** Suggested, then approved

Also block stolen staff phones.

**Example:** Sadia's phone is stolen. The owner blocks it from the admin page. The thief knows her password, but still can't get in.

**How to check:** A blocked phone loses access at once.

## REQ-145: Daily backup with a tested restore

**Status:** In development · **Agreed:** Suggested, then approved

**Example:** The server breaks on Tuesday. The team brings back Monday night's copy, and all the holes are there again.

**How to check:** A restore from yesterday's copy works.

## REQ-146: Monitoring

**Status:** Ready to test · **Agreed:** Suggested, then approved

Alert the owner when the server, GPS or warnings fail.

**Example:** The server stops at 2:00 am. The owner gets a message within minutes, before riders wake up.

**How to check:** Stopping the server sends an alert.

## REQ-147: Emergency stop

**Status:** In development · **Agreed:** Suggested, then approved

Admin can switch off a bad warning type for everyone.

**Example:** A mistake makes the app shout "Rail crossing" everywhere. The admin switches that type off, and it stops for everyone online.

**How to check:** The type stops on online phones within a minute.

## REQ-148: Safe app updates

**Status:** In development · **Agreed:** Suggested, then approved

Old versions keep working safely or ask to update.

**Example:** Karim hasn't updated for three months. His old app either still warns him correctly or clearly asks him to update.

**How to check:** An old version either works or asks to update.

## REQ-149: Weekly success numbers

**Status:** In development · **Agreed:** Suggested, then approved

Correct, wrong and missed warnings.

**Example:** On Sunday, the owner reads: 940 correct warnings, 30 wrong and 12 missed holes. Last week was worse, so the change helped.

**How to check:** The weekly numbers match a hand count.

## REQ-150: Wrong-warning button

**Status:** Ready to test · **Agreed:** Suggested, then approved

One tap after the ride.

**Example:** Karim was warned, but the road was fine. After parking, he taps "Wrong warning", and Sadia checks that place.

**How to check:** A tap sends that warning to review.

## REQ-151: Report serious holes to the city corporation

**Status:** In development · **Agreed:** Suggested, then approved

**Example:** The team sends the city corporation a serious hole with its photo, place and size, so it can be repaired.

**How to check:** A report can be sent for a serious hole.
