# Step 6a: who may work, and who a person is

Step 6 needs riders whose papers were checked. This part builds the service Identity with its pages on both phones and on the dashboard. It runs beside the ride work and meets it only through three messages. One commit for each task, pushed ten at a time.

## Defaults

| Topic | Default |
| --- | --- |
| Service | Identity is a service of its own, with its own database and its own two keys. Every paper number and every picture is locked with them before it is saved. No other service can ask for a paper (REQ-346). |
| One account | Everyone is a customer. A rider account is added to the same account and stays closed until the team approves it (REQ-249). |
| Steps | City and a friend's code, vehicle, face, National ID, driving licence, vehicle papers, certificate, lesson, then the check by the team (REQ-277). |
| Which papers | Each kind of vehicle has its own list, which admins change on the dashboard. The first list comes from [papers.json](../config/papers.json). A paper that is added later has a day from which it is needed, so nobody is stopped overnight. |
| One paper at a time | Each paper has its own state: waiting, accepted or refused with a reason. A refused one can be sent again at once. A new paper for one that is accepted waits beside it, so a rider who renews a licence early keeps working. |
| Last day | A paper with a last day stops the rider the day after it. The app reminds the rider 30 days before (REQ-210). |
| Who decides | Always a person. Nothing is accepted by itself. The team sees at once when the same number was sent from another account. |
| Seeing papers | Needs its own right. Each opened picture leaves a record with the person and the time. Pictures are never saved in the browser. |
| How long pictures stay | A refused or replaced picture is deleted after 30 days. The picture of an accepted paper goes 365 days after the paper ended. Both are settings. Everything goes when the account is closed. The law on keeping papers of drivers must be checked before the launch. |
| Lesson | Short pages and questions from [lesson.json](../config/lesson.json). The server holds the right answers, and the phone never gets them before the person answered. Four of five are enough at first, and it can be tried again at once (REQ-278). |
| Customers | A National ID is asked only for a free ride or a case that admins set. One number works for one account (REQ-487, 515). |
| Women riders and customers | The team marks it from the National ID during the check. It is sent only as a yes or no to the ride service, for the choices of REQ-272 and 504. Nobody has to give it. |
| Licences of the company | Each service has a switch. It can be on only while a saved licence is valid, and goes off by itself after its last day (REQ-209, 363). |
| Helmet and face before work | The app asks every 7 days, only when the phone stands still. The rider can send the photo a day early, so nobody waits at the start of work. A person decides until a model of our own is good enough. The photo is deleted after the decision (REQ-280, 497). Both numbers are settings, and the whole check can be switched off. Switched on again, everybody gets the full time first. |
| Refused photo | The rider can answer with a note and a new photo at once and may work until the last day. Only another person in the photo closes work at once. |
| Agreement | The rider agrees before the first photo. Someone who doesn't can ask the team for another way. |
| Someone who can't use the face check | The team can switch it off for one person, with a reason. |

## What other services get

| Message | Holds |
| --- | --- |
| `RiderProfileChanged` | Account, may work or not, kind of vehicle, the day until which the papers are good, a version |
| `PersonChecked` | Account, National ID checked or not, a version |
| `ServiceLicenceChanged` | Service, open or not, last day, a version |

A receiver compares the last day itself, so a late message can't keep a rider at work.

## Tasks

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 1 | Service Identity with its database, rights, settings and own keys | REQ-346 | Lost database, no keys, no right | It runs locally and in containers, is watched and backed up |
| 2 | Kinds of papers and the list for each vehicle | REQ-277 | Unknown paper, two people at once, a paper added for later | A changed list reaches the phone without an update |
| 3 | Rider account and vehicle | REQ-249, 277 | Started twice, another person's account, change of vehicle | A started account shows its open steps |
| 4 | Papers and locked pictures | REQ-210, 277, 346 | Wrong file, too large, sent twice, database read without a key | A picture can be read only through the service |
| 5 | Safety lesson | REQ-278 | Too few right, missing answer, unknown question | A rider can't work before passing |
| 6 | Check by the team | REQ-210, 277 | Two people at once, own papers, refused and sent again | A refused paper shows its reason and can be replaced |
| 7 | May work or not | REQ-210, 249 | Last day today, new paper needed, stopped rider, message sent twice | A licence that ended stops the rider the next day |
| 8 | National ID of customers | REQ-487, 515 | Same number twice, at the same moment, refused, closed account | The same number on a second account is refused |
| 9 | Licences and service switches | REQ-209, 363 | No licence, last day passed, taken away | A service without a valid licence can't be switched on |
| 10 | Own data, closing an account and cleaning | REQ-121, 143, 346 | Closed in the middle of a check, old pictures | Nothing of a closed account is left |
| 11 | Dashboard: check papers | REQ-210, 277 | Empty list, changed meanwhile, no right, keyboard only | A rider can be checked from the first paper to the approval |
| 12 | Dashboard: lists of papers, licences and services | REQ-209, 277, 363 | Wrong dates, no right | Admins change both without a developer |
| 13 | Phones: open a rider account | REQ-249, 277 | No internet, app closed halfway, camera refused | All steps work on Android and iPhone |
| 14 | Phones: lesson and answer of the team | REQ-277, 278 | Refused paper, stopped rider | The rider sees what is missing and why |
| 15 | Phones: National ID of a customer | REQ-487 | Used on another account, refused | The page says why it is asked |
| 16 | Helmet and face before work | REQ-280, 497 | Another person's face, no helmet, a wrong refusal, not due | A rider can't work while an asked check is open |
| 17 | Phones and dashboard: helmet and face | REQ-280, 497 | While moving, no agreement, camera refused | The app never asks during a ride |
| 18 | Name, photo and vehicle for the trip card | REQ-216, 476 | Stopped rider, closed account | A signed-in customer reads first name, face photo, vehicle and start day of a rider who may work now, and never a paper, the full name or the phone number. The number plate is not on this card. Rides tells Identity which trip is running, and Identity then shows the plate to that customer alone. This part comes with Rides |
| 19 | Try it all in containers | All | Restart in the middle, restored backup | The way from sign up to approval passes in the deploy check |
