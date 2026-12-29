# Architecture

This page describes the whole system. The tools are in [Technology](technology.md), and the first part being built is in [Step 1: foundation](foundation.md).

## Decided

| Topic | Decision | Requirement |
| --- | --- | --- |
| Phone apps | Android and iPhone, and every design must work for both. Android is built first until the owner decides which one opens first | REQ-107, 108 |
| Main server | ASP.NET Core Web API | REQ-426 |
| Pothole model | Python, used only for this part | REQ-133, 426 |
| Structure | Microservices, so new services don't break old ones | REQ-424 |
| Messages between services | Kafka | REQ-425 |
| Map | Google Maps first. OpenStreetMap later, chosen in the settings | REQ-431 |
| Hole data | In our own database, on our own map only | REQ-432 |
| Offline | Warnings for saved holes work without internet | REQ-092, 093 |

## Services

Start with four services. Split them further only when there is a clear need. The first split is Evidence, which holds uploads and reviews from [step 3](collecting-and-review.md), so that many videos never slow the hole map. The Python part is called Vision in the code.

```mermaid
flowchart TB
    App[Android and iPhone apps<br/>saved holes and warnings]
    Dash[Admin dashboard]
    subgraph Server["ASP.NET Core"]
        A[Accounts and admin]
        R[Rides, fares and payments]
        L[Live location, chat and warnings]
    end
    P[Pothole detection<br/>Python]
    K[[Kafka]]
    M[Map adapter<br/>Google Maps or OpenStreetMap]
    App --> A & R & L
    Dash --> A & R & L
    App --> M
    Dash --> M
    R --> M
    A & R & L <--> K
    K <--> P
```

| Service | Main job |
| --- | --- |
| Accounts and admin | Sign up, roles, settings, support, blocks and records |
| Evidence | Uploads, rider reports, staff rides and the review queue |
| Rides, fares and payments | Booking, matching, prices, rider fees, receipts, refunds and payouts |
| Live location, chat and warnings | Trip tracking, chat and calls, hole map updates, road blocks and nearby vehicles |
| Pothole detection | Finds holes in pictures and video, and sends results for review |

Each service keeps its own data. No service reads another service's database.

## Design rules

1. **A warning never waits for the network.** The phone holds the nearby holes and decides by itself.
2. **Kafka is for work that can wait a moment,** such as checking a new video. It is never in the path of a warning on the phone.
3. **The map company can be replaced.** The app and the services use our own map adapter. The map, place search and routes change together.
4. **Settings are data, not code.** Each one has a safe default, limits, a history and an undo.
5. **A service that needs a licence stays off** until the licence is saved.
6. **Old app versions keep working** or ask for an update.
7. **New services are added beside the old ones.** Adding food or parcels must not change how rides work.

## How a new hole reaches a rider

```mermaid
sequenceDiagram
    participant S as Staff phone
    participant D as Pothole detection
    participant T as Review team
    participant W as Hole map
    participant R as Rider phone
    S->>D: Video, GPS and time
    D->>D: Find the hole, blur faces and plates
    D->>T: Possible hole with pictures
    T->>W: Approve, set type and level
    W->>R: Send changes when online
    R->>R: Warn before the hole, even offline
```

## Not chosen yet

Hosting, the payment company and the final pothole model. See [open decisions](planning.md#open-decisions).
