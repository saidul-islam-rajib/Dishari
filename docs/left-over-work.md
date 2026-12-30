# Step 5a: what the earlier steps left out

A comparison of all requirements with the plans of steps 1 to 5 showed some that no plan had named. They don't need rides or payments, so they are built now, before step 6. Filming that stops on a hot or full phone (REQ-239) was found built already. One commit each, pushed ten at a time.

## Defaults

| Topic | Default |
| --- | --- |
| Safety checkup | A card on the account page with the number of finished steps. Steps now: an emergency contact who agreed, a sound for warnings, the phone's location, the medical card. Sharing a trip and the trip code join with step 6. A step that the phone or a setting doesn't offer is left out of the count (REQ-467). |
| Vehicle and seat | Chosen before a ride and remembered: the vehicle, and driver or passenger. Only a passenger can report while moving. The app asks once, and a change during a ride waits for a stop (REQ-112, 113). |
| Near-crash | Hard braking or a sudden swerve during a ride marks the place. The rider isn't disturbed. The phone finds both from the speed and direction of GPS, so a hole that shakes the phone or a dropped phone makes no mark. The mark holds the place, the direction and the hour. It leaves only with its own yes, because the text about ride numbers promises that no place is sent. Three riders at one place put it before the team. It never warns by itself (REQ-135). |
| Support office | The team enters offices with an address, opening hours and visits per half hour. A person books, changes or cancels a visit in the app. An office without hours can't be booked (REQ-394). |
| Real messages | The phone shows every message that the team sent to this account. One tap reports a fake as a question of its own kind (REQ-349). |
| Privacy page | The server can already give and delete all data. The phone gets the page for it: what is kept, why and for how long, with each choice, the download and the closing of the account in one place (REQ-121, 142, 143, 468). |
| Serious holes | The team makes one letter for a road office with the holes, sizes, pictures without faces and places, and sends it from its own mail. The dashboard keeps the day it was sent (REQ-151). |
| Yes or no after a ride | Only for finds from the person's own filmed ride, shown after parking. The answer goes to the review as a hint, and a team member still decides (REQ-044). |
| Slowing down | The phone compares the speed at a known danger with the speed 300 metres before it. It sends only sums, with the other counts of the ride and only after a yes. Passes without a warning come from kinds that the rider switched off and from warnings that came to nothing. The app never holds a warning back to measure. The page Rides answers with the difference and its error at 95 percent, and says when there are too few passes, vehicles or phones. The consent text has a new version, so riders are asked again (REQ-242, 243). |
| Replay | People who film rides can replay their own sent rides in the app, with the map and settings of now. The page can share a file with the route, the map around it and the settings, so the same check can be repeated later. The rides `replay-*.json` in `tests/phone-samples` run in every test with their expected warnings. Only invented rides may be kept there, because the repository is public (REQ-241). |
| Picture guide | A dashboard page lists every kind that can be marked and what to leave out, each with its rule. A member who settles marks adds example pictures from the pictures of the model. Kinds to leave out until the owner has looked at pictures: thin cracks, a worn surface and tiny holes below both limits of the lowest LGED level (REQ-089). |
| Official words | Only words that were checked in an official text have a source: the pothole and the broken edge from RHD, the three sizes from LGED. Every other label says openly that it is our own word. Words, rules and sources stand in `config/training.json`, and a guide with a gap or an unknown source stops the service from starting (REQ-091). |
| More ways to sign in | The team has a second step from an authenticator app since step 1. Customers get the same as a choice, with ten spare codes and a backup number. No password (REQ-144, 475). |
| Finger, face or PIN | A key in the safe part of the phone opens the account after the phone's own lock is answered. It replaces both steps, because the phone and the finger or PIN are two proofs. It belongs to one phone. A new phone, an approved recovery and signing out everywhere remove it. Android phones older than version 11 keep the code. Passkeys that move between phones need the public web address, so they join when the system is hosted (REQ-389, 475). |

## Tasks

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 1 | Safety checkup | REQ-467 | Nothing done, all done, a step switched off by a setting | Each finished step raises the number, and an open step leads to its page |
| 2 | Vehicle and seat | REQ-112, 113 | Never chosen, changed during a ride, driver tries to report | The choice is saved with each ride |
| 3 | Near-crash marks on the phone | REQ-135 | Pothole hit, dropped phone, bad position, no agreement | A drawn hard brake makes one mark |
| 4 | Near-crash marks before the team | REQ-135 | One rider many times, three riders, a known hole there | A place with three riders is in the review |
| 5 | Support offices and visits | REQ-394 | Full half hour, closed day, two people at once, past time | A visit can be booked only once and only in opening hours |
| 6 | Visits on the phone and the dashboard | REQ-394 | No office, cancelled by the office, offline | A booked visit shows for the person and the team |
| 7 | Real messages and fakes | REQ-349 | No message, signed out, a fake reported twice | A real message is on the page and a fake can be reported |
| 8 | Privacy page, download and closing the account | REQ-121, 142, 143, 468 | A part doesn't answer, an open case, a change of mind | One file holds everything, and a closed account leaves nothing that isn't required by law |
| 9 | Letter for a road office | REQ-151 | No picture, no office for the road, sent before | A letter can be made for a serious hole |
| 10 | Yes or no after a ride | REQ-044 | No finds, app closed halfway, a shadow | A find waits for a team member with the answer beside it |
| 11 | Second step from an authenticator app for customers | REQ-475 | Wrong code, old code, lost phone, used twice | A person who switched it on can't sign in with a code from a message alone |
| 12 | Passkeys and fingerprint or face | REQ-389, 475 | No lock on the phone, removed key | A person signs in without waiting for a message |
| 13 | Do warnings slow riders down | REQ-242, 243 | Too few rides, no agreement, one bike or phone kind | A report compares speed near holes with and without a warning |
| 14 | Replay of a saved ride | REQ-241 | Damaged file, old settings | The same ride gives the same warnings each time |
| 15 | Picture guide and official words | REQ-089, 091 | A kind without a picture, an unknown word | Every label has an official word, and the guide shows what is ignored |
