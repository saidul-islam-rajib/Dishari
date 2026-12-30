# Step 5: emergency and support

Step 5 is 22 tasks, one commit each, pushed in two groups. It ends with an emergency button that works without internet, a check after a hard fall, contacts who are told, and a team that answers alerts and questions.

## Defaults

| Topic | Default |
| --- | --- |
| Service | One new service, Support, holds alerts, contacts, checked numbers and tickets. It is apart from Accounts and Live, so neither a flood of questions nor a fault there can stop an emergency alert. |
| Calling | The app opens the phone's dialler with the emergency number. It never calls by itself and never waits for our server (REQ-196). The number is a setting, 999 at first. Tests use an invented number. |
| What the app never says | That help is coming, that the ambulance is free, or that 999 can see the place (REQ-196, 200). |
| While riding | The button works only after the bike stopped, because a rider must not use the phone while riding. The check after a fall comes by itself. |
| Checked numbers | Each number has an office, a kind, a source, opening hours and the day of its last check. The team keeps the list on the dashboard, and the phone saves it. A number that was never checked is never shown. After 90 days without a check the team is reminded, and the rider sees the date (REQ-203). |
| Place in words | The nearest road and landmark that the phone has saved, the coordinates, the direction, the accuracy in metres and the age. Without a saved name it shows the coordinates alone. |
| Suspected crash | Only during a ride: a hard hit, a fast drop in speed and then no movement. Each limit is a setting. A hard hole with the ride going on, and a dropped phone without a loss of speed, start nothing. In a tunnel, only a phone that lies completely still counts. The limits were tried with drawn rides only, so real rides must confirm them before the launch. |
| Countdown | 30 seconds, loud, with one large button. Then the contacts and the team are told. The app never calls 999 by itself (REQ-197). Android phones are made louder for the question, an iPhone keeps its own loudness. When the phone closes the app during the question, it asks again from the start. |
| Emergency contacts | Up to five. Each agrees with a code that we send to their phone, as a guardian does. They can stop it at any time with a link in the message (REQ-201). |
| Telling the contacts | With internet, our server sends the messages. Without it, or when the server doesn't answer in time, the phone does it. |
| Nobody told twice | The phone tells the server whom it has told, and the server leaves them out. One case stays: when the server got the alert but its answer was lost, a contact can get both messages. That is better than none. |
| SMS from an Android phone | Google Play allows an app to send SMS for [emergency alerts](https://support.google.com/googleplay/android-developer/answer/10208820), after its review. Until that is approved, or when the rider refuses the permission, the app opens a ready SMS, and the rider presses Send. |
| SMS from an iPhone | Always a ready SMS, because Apple allows no other way. The app says clearly that it wasn't sent yet. |
| Without an account | The call, the numbers and the place in words work. Alerts to the team and to contacts need an account. |
| On duty | A team member says on the dashboard that they are on duty. When nobody is, the app says so at once (REQ-204). Duty ends by itself after 12 hours, so nobody stays on the list by mistake. |
| Steps for an alert | Take it, call the rider, call a contact, call 999, close with a result. Every step is recorded with its person and time. An alert that nobody takes within 2 minutes warns everybody on duty again, with a message to their phone. Only the person who took the alert sees the phone numbers. A second person can take it over, which is recorded too. No reason is asked for, because typing one costs time. |
| Practice alerts | The team can start one. It takes the same way, is marked as practice, and never reaches a real contact. |
| Tickets | Each has a number, a kind, a state, a person in charge and a time to answer by. A new ticket goes to the member on duty with the fewest open ones. A late one goes to a senior (REQ-126, 199, 333). When nobody is on duty, it goes to the one with the fewest open tickets of all who may answer. |
| Time to answer a ticket | 8 support hours, and 30 minutes at any hour for somebody who is hurt. Both are settings. |
| Name of the person who answers | Each member chooses the name that riders see, and can't answer before that. |
| A closed ticket | It opens again when the rider writes within 30 days, which is a setting. After that a new one is needed. |
| "I am hurt" | It always shows the emergency number first, before any form. |
| Support hours | A setting. The app shows the real hours and never promises an answer outside them. |
| Accident report | The rider makes it, sees all of it first and picks who gets it, with the phone's own list of apps. It stays on the phone, so our server keeps no report, and it works without an account and without internet. The app asks the rider not to write who was at fault. Pictures go to our server only after a tap, to hide faces and plates. They come back to the phone, and the server deletes its copy (REQ-205). The phone deletes a report after 365 days, which is a setting. |
| Government aid | A link and a reminder. Riders are told 30 days until BRTA confirms its limit. The app shows the last day in the accident report and reminds the rider 10 days before it. The days and the link are settings (REQ-206). A [newspaper](https://www.jugantor.com/national/1180512) of 7 November 2026 says 90 days, so after 30 days the app sends the rider to BRTA instead of saying that it is too late. |
| The right road office | The team writes on each road office which roads it looks after. An office without roads is shown for all other roads (REQ-191). |
| How long things are kept | Alerts and tickets for 365 days after they close, places in them for 90 days. Both are settings. Everything of a person leaves with the account, unless a case is still open. |
| Shake alert | Off until a person switches it on. It works only while the app is on the screen and rests during a ride, so that a bad road starts nothing. A countdown of 10 seconds comes first, and one tap stops it. The limits are settings. |
| Siren | Starts after the countdown of a shake alert, ends after 5 minutes or with a tap, and can be switched off. |
| Secret signal | Off until a person picks a sign: hold the Map button for 3 seconds, or press volume down five times, which only an Android phone allows. A trial sends nothing. |
| Who hears of a secret alert | The team and the contacts. Both are asked not to call. The phone shows nothing and rings nothing. It needs internet and never sends an SMS from the phone, because that would stay visible there. |
| Medical card | A person's own choice, with a name, blood group, allergies and medicines. It is locked on the phone, left out of phone backups and never sent. It stays after signing out or closing the account, and goes when somebody else signs in. |
| Who can read the medical card | Whoever opens the emergency page. After an unanswered crash or shake question, an Android phone shows that page while it is locked. An iPhone doesn't allow this, so the app points to Apple's Medical ID. |
| Messages | The pretend sender carries them until there is an SMS company. |

## Left for later steps

Sharing a trip, the safety line during a trip, the question after a trip and the trip video need trips, so they come with step 6 (REQ-202, 392, 393, 500). The owner approved the waiting suggestions on 30 December 2026. The shake alert, the secret signal and the medical card are tasks 20 and 21 (REQ-498, 501, 514). The helper that answers questions comes with step 7 (REQ-512). Sound recording is not built until the law is checked (REQ-499).

## Tasks

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 1 | Service Support with its database, rights and settings | REQ-190, 199 | Start without Kafka, wrong settings, no right | The service runs locally and in containers, and is watched |
| 2 | Checked numbers | REQ-203 | Never checked, too old, wrong number, two people at once | An unchecked number never leaves the server |
| 3 | Numbers page on the dashboard | REQ-203 | Empty list, old check, no right, keyboard only | A changed number reaches phones without an update of the app |
| 4 | Emergency button on both phones | REQ-136, 190, 196, 198 | No internet, no account, first start, while riding | Two taps open the dialler with the test number |
| 5 | Place in words | REQ-200 | No place yet, old place, poor GPS, unnamed road | It shows without internet, with its accuracy and age |
| 6 | Emergency contacts on the server | REQ-201 | Sixth contact, own number, refused, stopped, asked too often | Only a contact who agreed can be told |
| 7 | Emergency contacts on the phones | REQ-201 | No internet, waiting contact, removed contact | The phone knows the agreed contacts without internet |
| 8 | Raise an alert | REQ-201, 204 | Sent twice, no contact, account closed, message not delivered | Each contact is told once, and a failure is shown |
| 9 | Alert without internet | REQ-198, 201 | Permission refused, no signal, internet returns in the middle | The ready SMS holds the place, and nobody is told twice |
| 10 | Notice a crash | REQ-197 | Hard hole, dropped phone, hard stop at a light, tunnel, recorded rides | Drawn crashes are found, and the bumpy test rides start nothing |
| 11 | "Are you okay?" | REQ-197 | Answer at the last second, locked screen, call coming in, app closed | No answer raises the alert once, and one tap stops it |
| 12 | Duty and the steps of an alert | REQ-204 | Nobody on duty, two people take it, not taken in time, practice | A practice alert records every step and its time |
| 13 | Alerts page on the dashboard | REQ-204 | New alert while reading, no right, sound off | A new alert is heard and seen within seconds |
| 14 | Support tickets | REQ-126, 189, 199 | No person on duty, late, closed and opened again, flood of tickets | None is ever without a person in charge |
| 15 | Help on the phones | REQ-189, 199, 395 | No internet, "I am hurt", closed talk | A question reaches the team, and the answer comes back |
| 16 | Tickets page on the dashboard | REQ-126, 199 | Late first, given to another person, no right | A ticket is followed from open to closed |
| 17 | Accident report | REQ-191, 205 | No picture, no place, not sent, account closed | Nothing leaves before the rider taps Send |
| 18 | Government aid and the right road office | REQ-191, 206 | Unknown road, last day, date passed | The right office and the last date are shown |
| 19 | Safety check before a ride and a wrong place on the map | REQ-207, 208 | Skipped, already riding, correction refused | The check takes under 10 seconds and never shows while moving |
| 20 | Shake alert with a siren, and a secret help signal | REQ-498, 514 | Bumpy road, dropped phone, switched off, made by mistake | Recorded bumpy rides start nothing, and a secret alert shows and rings nothing on the phone |
| 21 | Medical card | REQ-501 | Empty card, locked screen, account closed | It is saved only on the phone, and a helper can read it |
| 22 | Whole step in a test | REQ-190, 198, 204 | No internet, server away, nobody on duty | An alert goes from a phone to a contact and the team, and is closed |

## Only the owner can bring

- An SMS company that also delivers at night, before the launch.
- People who are on duty, and the hours they answer.
- Google's approval for emergency SMS, asked from the owner's Play account.
- A check of the emergency numbers and of the aid rules by a person who calls the offices.

## Exit check

- [ ] The call, the place in words and the message to a contact work with mobile data off.
- [ ] A crash without an answer tells the test contact once, and "I'm okay" stops it.
- [ ] A practice alert records every step and its time.
- [ ] No ticket is without a person in charge.
- [ ] Both phones were tried on a real road. This waits for real phones.
