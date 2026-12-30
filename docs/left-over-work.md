# Step 5a: what the earlier steps left out

A comparison of all requirements with the plans of steps 1 to 5 showed some that no plan had named. They don't need rides or payments, so they are built now, before step 6. One commit each, pushed ten at a time.

## Defaults

| Topic | Default |
| --- | --- |
| Safety checkup | A card on the account page with the number of finished steps. Steps now: an emergency contact who agreed, a sound for warnings, the phone's location, the medical card. Sharing a trip and the trip code join with step 6. A step that the phone or a setting doesn't offer is left out of the count (REQ-467). |
| Hot or full phone | The phone's own heat warning and the free space decide. Filming stops, and riding with warnings goes on (REQ-239). |
| Vehicle and seat | Chosen before a ride and remembered: the vehicle, and driver or passenger. Only a passenger can report while moving. The app asks once, and a change during a ride waits for a stop (REQ-112, 113). |
| Near-crash | Hard braking or a sudden swerve during a ride marks the place. The rider isn't disturbed. The mark leaves only when the rider agreed to share ride numbers, and three riders at one place put it before the team. It never warns by itself (REQ-135). |
| Support office | The team enters offices with an address, opening hours and visits per half hour. A person books, changes or cancels a visit in the app. An office without hours can't be booked (REQ-394). |
| Real messages | The phone shows every message that the team sent to this account. One tap reports a fake as a question of its own kind (REQ-349). |
| Privacy page | What is kept, why and for how long, with each choice, the download and the closing of the account in one place (REQ-121, 142, 143, 468). |
| Serious holes | The team makes one letter for a road office with the holes, sizes, pictures without faces and places, and sends it from its own mail. The dashboard keeps the day it was sent (REQ-151). |
| Yes or no after a ride | Only for finds from the person's own filmed ride, shown after parking. The answer goes to the review as a hint, and a team member still decides (REQ-044). |
| More ways to sign in | A second step from an authenticator app, optional for customers and required for the team, then passkeys. No password (REQ-144, 389, 475). |

## Tasks

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 1 | Safety checkup | REQ-467 | Nothing done, all done, a step switched off by a setting | Each finished step raises the number, and an open step leads to its page |
| 2 | Hot or full phone stops filming | REQ-239 | Hot at the start, hot during a ride, cools down, no free space | Filming stops and warnings go on |
| 3 | Vehicle and seat | REQ-112, 113 | Never chosen, changed during a ride, driver tries to report | The choice is saved with each ride |
| 4 | Near-crash marks on the phone | REQ-135 | Pothole hit, dropped phone, bad position, no agreement | A drawn hard brake makes one mark |
| 5 | Near-crash marks before the team | REQ-135 | One rider many times, three riders, a known hole there | A place with three riders is in the review |
| 6 | Support offices and visits | REQ-394 | Full half hour, closed day, two people at once, past time | A visit can be booked only once and only in opening hours |
| 7 | Visits on the phone and the dashboard | REQ-394 | No office, cancelled by the office, offline | A booked visit shows for the person and the team |
| 8 | Real messages and fakes | REQ-349 | No message, signed out, a fake reported twice | A real message is on the page and a fake can be reported |
| 9 | Privacy page, download and closing the account | REQ-121, 142, 143, 468 | A part doesn't answer, an open case, a change of mind | One file holds everything, and a closed account leaves nothing that isn't required by law |
| 10 | Letter for a road office | REQ-151 | No picture, no office for the road, sent before | A letter can be made for a serious hole |
| 11 | Yes or no after a ride | REQ-044 | No finds, app closed halfway, a shadow | A find waits for a team member with the answer beside it |
| 12 | Second step from an authenticator app | REQ-144, 475 | Wrong code, old code, lost phone, used twice | The team can't sign in with a code from a message alone |
| 13 | Passkeys and fingerprint or face | REQ-389, 475 | No lock on the phone, removed key | A person signs in without waiting for a message |
| 14 | Do warnings slow riders down | REQ-242, 243 | Too few rides, no agreement, one bike or phone kind | A report compares speed near holes with and without a warning |
| 15 | Replay of a saved ride | REQ-241 | Damaged file, old settings | The same ride gives the same warnings each time |
| 16 | Picture guide and official words | REQ-089, 091 | A kind without a picture, an unknown word | Every label has an official word, and the guide shows what is ignored |
