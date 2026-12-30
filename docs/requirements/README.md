# Requirements

Dishari has 545 requirements. This folder holds 534 of them, copied from the master list on 30 December 2026. The other 11 stay in the owner's private list. The owner has agreed to all of them.

The master list is the only place where requirements are added or changed. If this copy and the master list differ, the master list is right.

## Areas

| No. | Area | Total | Undeveloped | In development | Ready to test | Later |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | [Warnings](01-warnings.md) | 30 | 3 | 10 | 17 | 0 |
| 2 | [Road problem types](02-road-problem-types.md) | 21 | 0 | 21 | 0 | 0 |
| 3 | [Reporting and approval](03-reporting-and-approval.md) | 21 | 1 | 5 | 15 | 0 |
| 4 | [Finding holes](04-finding-holes.md) | 11 | 3 | 4 | 4 | 0 |
| 5 | [Dhaka roads and conditions](05-dhaka-roads-and-conditions.md) | 15 | 2 | 10 | 3 | 0 |
| 6 | [AI model](06-ai-model.md) | 19 | 0 | 11 | 8 | 0 |
| 7 | [Offline and updates](07-offline-and-updates.md) | 8 | 0 | 3 | 5 | 0 |
| 8 | [Admin and team](08-admin-and-team.md) | 8 | 0 | 4 | 4 | 0 |
| 9 | [Riders and languages](09-riders-and-languages.md) | 11 | 0 | 7 | 4 | 0 |
| 10 | [Live vehicles](10-live-vehicles.md) | 7 | 7 | 0 | 0 | 0 |
| 11 | [Privacy, security and law](11-privacy-security-and-law.md) | 18 | 5 | 9 | 4 | 0 |
| 12 | [Cost, storage and dates](12-cost-storage-and-dates.md) | 8 | 5 | 2 | 1 | 0 |
| 13 | [Crash response](13-crash-response.md) | 2 | 0 | 1 | 1 | 0 |
| 14 | [Operations and launch](14-operations-and-launch.md) | 15 | 1 | 9 | 5 | 0 |
| 15 | [Working together](15-working-together.md) | 9 | 8 | 1 | 0 | 0 |
| 16 | [App safety and misuse](16-app-safety-and-misuse.md) | 25 | 2 | 2 | 21 | 0 |
| 17 | [Support and emergency](17-support-and-emergency.md) | 27 | 6 | 2 | 19 | 0 |
| 18 | [Ride services](18-ride-services.md) | 16 | 5 | 4 | 0 | 7 |
| 19 | [Ride booking](19-ride-booking.md) | 75 | 75 | 0 | 0 | 0 |
| 20 | [Accounts and sign up](20-accounts-and-sign-up.md) | 29 | 21 | 6 | 2 | 0 |
| 21 | [Drivers and couriers](21-drivers-and-couriers.md) | 31 | 27 | 0 | 0 | 4 |
| 22 | [Food delivery](22-food-delivery.md) | 23 | 0 | 0 | 0 | 23 |
| 23 | [Parcel and courier](23-parcel-and-courier.md) | 21 | 0 | 0 | 0 | 21 |
| 24 | [Vehicle rentals](24-vehicle-rentals.md) | 6 | 0 | 0 | 0 | 6 |
| 25 | [Online shop](25-online-shop.md) | 12 | 0 | 0 | 0 | 12 |
| 26 | [Wallet and payments](26-wallet-and-payments.md) | 11 | 4 | 0 | 0 | 7 |
| 27 | [Complaints and refunds](27-complaints-and-refunds.md) | 7 | 6 | 0 | 0 | 1 |
| 28 | [Running the services](28-running-the-services.md) | 12 | 8 | 2 | 0 | 2 |
| 29 | [Chat, calls and ratings](29-chat-calls-and-ratings.md) | 10 | 10 | 0 | 0 | 0 |
| 30 | [Technology](30-technology.md) | 6 | 1 | 2 | 3 | 0 |
| 31 | [Discounts and company money](31-discounts-and-company-money.md) | 10 | 10 | 0 | 0 | 0 |
| 32 | [Bike tracker](32-bike-tracker.md) | 10 | 10 | 0 | 0 | 0 |
| | **All areas** | **534** | **220** | **115** | **116** | **83** |

## How to read a requirement

- **REQ number:** permanent. It is never changed or used again, so use it in branches, commits and tests.
- **Status:** where the work stands. See the table below.
- **Agreed:** how the owner agreed to it. Either they decided it, they approved a suggestion, or it was a default they didn't change.
- **"Suggested way" in the text:** one possible way to do it. It can change in planning. The rest of the requirement can't change without the owner.
- **Example:** a short story that shows what should happen.
- **How to check:** the test that must pass before the requirement counts as done.

The people in the stories are made up. Karim, Nila and Jamal are riders, Salma is a passenger, Rana is a bicycle courier, Mitu has a restaurant, Habib has a shop, and Sadia and Rafi are staff. Places are called Place A to Place E. Dates and scores in the stories are examples, not results.

## Statuses

| Status | Meaning |
| --- | --- |
| Undeveloped | In scope now. Nobody has started it. |
| Later | Out of scope for now, and may be added in the future. |
| In development | Being built now. |
| Ready to test | Built, and waiting for the tester. |
| Needs fix | Not working. The reason is written down. |
| Ready for approval | Passed its test, and waiting for the owner's approval. |
| Developed | Built, tested and approved. |
| Blocked | Can't continue. What it waits for is written down. |

## Ideas that were replaced

Don't bring these back.

| Old idea | Replaced by |
| --- | --- |
| Three reports from one rider count as three riders | They go to team review (REQ-040) |
| Holes go on the map automatically from the start | Every hole gets a manual review first. Admin can turn this off later, and then three different riders add a hole automatically (REQ-428, REQ-039) |
| Survey vehicle, 3D camera, radar or precise GPS equipment | Phones and software only, except maybe one GPS unit and a tracker on the bike (REQ-061) |
| Public pothole photos | Our own data only (REQ-080) |
| iPhone app first | Both Android and iPhone are needed. Android is built first until the owner decides (REQ-107) |
| Holes less than 2 m apart are one place | 5 m (REQ-007) |
| Reminder when the saved map is 7 days old | Old data is fine offline, with no reminder (REQ-095) |
| Warn 100 to 200 m ahead, for the whole road width | 200 to 400 m ahead, for the rider's own lane (REQ-001, REQ-004) |
| Two languages from the start | English now, Bangla later (REQ-111) |
| Chat from an old ride can only be read | Chat stays open until one person stops it (REQ-419) |
| Every service is built from the start | Rides and road safety now, other services later (REQ-451) |

## Words used here

| Word | Meaning |
| --- | --- |
| CNG | A three-wheeled taxi that runs on compressed natural gas |
| BRTA | Bangladesh Road Transport Authority |
| RHD | Roads and Highways Department |
| LGED | Local Government Engineering Department |
| WASA | The water supply and sewerage authority |
| Rider | In ride booking, the person who drives the bike. In warnings, anyone riding with the app |
| Goli | A narrow alley |
