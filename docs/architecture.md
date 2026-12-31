# Architecture

This is the design of the whole product: what is built, and what is planned up to the first public launch.

| Page | What is in it |
| --- | --- |
| This page | The people, the services, how a service is made inside, and the design rules |
| [Safety flows](architecture/safety-flows.md) | Sign-in, collecting, review, warnings, reports, misuse and emergency |
| [Ride flows](architecture/ride-flows.md) | Rider profile, booking, matching, the trip, history, chat, complaints and live vehicles |
| [Changing and cancelling](architecture/cancelling.md) | Free time, fines, who gets them, and pauses |
| [Money flows](architecture/money.md) | Prices, ride packages, discounts, free rides, payouts and the company account |
| [More features](architecture/more-features.md) | Help signals, friends, prices, school rides and other features approved on 30 December |
| [Bike tracker](architecture/bike-tracker.md) | Finding a parked bike with a tracker device |
| [Visited places](architecture/visited-places.md) | Districts and thanas a rider has visited, and where they ride most |
| [Page states](architecture/page-states.md) | Loading, slow or no internet, errors, maintenance and old app versions |
| [Data](architecture/data.md) | The database of each service, with its tables and links |
| [Messages](architecture/messages.md) | Every Kafka message, who sends it and who reads it |
| [Security](architecture/security.md) | Attacks, false data, limits, closed parts, phones and load |
| [Running it](architecture/running.md) | Servers, growth, failures, security, monitoring and backups |

The tools are in [Technology](technology.md), and the build order is in [Planning](planning.md#build-order).

## What the marks mean

| Mark | Colour in diagrams | Meaning |
| --- | --- | --- |
| **Built** | Green | The code and its tests exist. The tester and the owner still have to approve it. |
| **Building** | Yellow | Part of the step being built now, [step 4](pothole-model.md). |
| **Planned** | Grey, broken line | Designed here for a later step before the launch. It can still change when that step starts. |
| **Later** | White, dotted line | After the launch. Only its place in the system is designed. |

## The whole system

```mermaid
flowchart TB
    Rider([Rider or driver])
    Passenger([Passenger])
    Staff([Staff who collect holes])
    Team([Admin and team])

    subgraph Ours["Dishari"]
        App["Phone app<br/>Android and iPhone"]
        Dash["Admin dashboard<br/>web"]
        Server["Server<br/>gateway and services"]
    end

    Maps["Map company<br/>Google Maps, later OpenStreetMap"]
    Sms["WhatsApp, SMS, email<br/>and voice call companies"]
    Push["Phone notifications<br/>Google and Apple"]
    Pay["Payment company<br/>bKash, cards"]
    Calls["Call company<br/>hides phone numbers"]
    Insurance["Insurance company"]
    E999["999, over the phone network"]
    Bike["Tracker on the bike"]

    Rider & Passenger & Staff --> App
    Team --> Dash
    App <--> Server
    Dash <--> Server
    App --> Maps
    Dash --> Maps
    App -. dialled by a person .-> E999
    Server --> Sms & Push & Pay & Calls & Insurance
    Server -. routes and place search .-> Maps
    Bike -. signals .-> Server

    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class App,Dash,Server,Maps built
    class Sms,Push,Pay,Calls,Insurance,E999,Bike planned
```

Each outside company sits behind our own interface with a pretend version, so tests never call it and it can be replaced (REQ-343). The Google map and the SMS sender are written against that interface today. The real key and the real SMS company are still missing.

## The services

```mermaid
flowchart TB
    App["Phone app"]
    Dash["Dashboard"]
    G["Gateway<br/>routes, limits, old app versions"]

    subgraph Now["Built"]
        A["Accounts<br/>people, roles, settings, records"]
        L["Live<br/>hole map, conditions, road lines"]
        E["Evidence<br/>uploads, reports, review, misuse"]
        V["Vision, Python<br/>checks and blurs files"]
        S["Support<br/>tickets, emergency, complaints"]
        D["Identity<br/>papers, vehicles, rider approval"]
        P["Payments<br/>money book, refunds, payouts"]
    end

    subgraph Next["Planned before launch"]
        N["Talk<br/>chat, calls, notifications"]
        R["Rides<br/>booking, trips, packages, campaigns"]
        T["Tracking<br/>live places of trips and vehicles"]
    end

    K[["Kafka"]]

    App & Dash --> G
    G --> A & L & E & S & D & P
    G -.-> N & R & T
    A & L & E & V & S & D & P <--> K
    N & R & T <-.-> K

    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    classDef building fill:#fff3c4,stroke:#9a6700,color:#3b2300
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class App,Dash,G,A,L,E,V,K built
    class S,D,P building
    class N,R,T planned
```

| Service | State | What it owns | Why it is apart | Step |
| --- | --- | --- | --- | --- |
| Accounts | Built | People, phones, sign-in, roles, agreements, settings, records of actions | Every other service needs it, and it changes rarely | 1 |
| Live | Built | Dangers and their history, conditions, road lines, counts of rides | It must stay fast and small, because warnings depend on it | 2 |
| Evidence | Built, growing | Uploads, reports, review decisions, trust and misuse | A flood of videos must never slow the hole map (REQ-174) | 3 |
| Vision | Built, growing | No database. It checks, blurs and cuts files, and gets the pothole model in step 4 | It needs Python and much processor time (REQ-426) | 3, 4 |
| Support | Being built | Tickets, emergency alerts, emergency contacts, checked numbers, complaints | It must work when rides or payments don't | 5 |
| Talk | Planned | Chats, call records, message box, notifications | Chats are kept for years and places are not (REQ-365) | 5, 6 |
| Identity | Built, growing | Rider sign up, papers, vehicles, lessons, the National ID of passengers who want free rides, licences of the company | Identity papers must be separate from everything else (REQ-346, 487) | 6 |
| Rides | Being built | Prices, bookings, offers, trips, receipts, history, ratings, profiles, saved places, ride packages, campaigns | It is the heart of the ride business | 6, 7 |
| Tracking | Being built | Who is online and where, trip paths, nearby vehicles, bike trackers | It writes every few seconds, and deletes soon (REQ-117) | 6, 8 |
| Payments | Built, growing | Money book, charges, refunds, fees owed, payouts, the company account | Money needs its own rules, records and rights (REQ-341) | 7 |

The first idea in REQ-424 was about four services. The design now has ten, because uploads, identity papers, live places, chats and money each have a different speed, a different deletion time or a different group of staff who may see them. Every one starts as one small service made from the same building blocks, and all of them can run on one computer.

The older plan put chat and trip tracking into Live, and support into Accounts. This page replaces it.

## Who may call whom

- The apps and the dashboard call only the **gateway**, at `/api/{service}/...`.
- Services tell each other what happened through **Kafka**. The list is in [Messages](architecture/messages.md).
- A service that often needs a fact from another one keeps its own small copy, made from messages. Live and Evidence already do this with settings, staff rights and closed sessions.
- A direct call between services is allowed only when a person is waiting and an old answer would be wrong. There are two such calls in the plan: Rides asks Tracking for riders nearby, and Tracking asks Rides for the exact pickup and road of a trip, so that no exact place goes through Kafka. Both have a time limit and a safe answer when the other side is silent. A price reaches Payments as a message, and the phone names only the order it pays for, so a phone can't invent an amount.
- No service reads another service's database.

## Inside a service

```mermaid
flowchart LR
    Api["Api<br/>addresses, sign-in check"]
    Infra["Infrastructure<br/>database, Kafka, companies"]
    App["Application<br/>commands, queries, rights"]
    Domain["Domain<br/>rules, no tools"]
    Contracts["Contracts<br/>messages for others"]

    Api --> App
    Infra --> App
    App --> Domain
    App --> Contracts
    Api -. starts .-> Infra

    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    class Api,Infra,App,Domain,Contracts built
```

Tests refuse a wrong arrow. The allowed ones are in [architecture.json](../config/architecture.json).

One request always takes the same path:

```mermaid
sequenceDiagram
    participant C as App or dashboard
    participant G as Gateway
    participant A as Api
    participant P as Command pipeline
    participant H as Handler and domain
    participant D as Database
    participant K as Kafka
    C->>G: Request with a short token
    G->>G: Limits, size and app version
    G->>A: Pass on
    A->>P: Command
    P->>P: Right, input and record of the action
    P->>H: Run in one transaction
    H->>D: Save the change and the message together
    D-->>C: Answer
    D->>K: Send the message afterwards
    Note over D,K: If Kafka is off, the message waits in the database
```

The message is saved in the same transaction as the change (the outbox), and the reader remembers what it has handled (the inbox). So a message is never lost, and handling it twice changes nothing.

## Inside the phone app

```mermaid
flowchart TB
    subgraph Phone["Phone"]
        Screens["Shared screens"]
        subgraph Core["Shared code without screens or network"]
            Filter["Place and speed filter"]
            Match["Road matching"]
            Decide["Warning decision"]
        end
        Saved[("Saved on the phone<br/>hole map, settings, texts, waiting reports")]
        Signals["Voice, text, vibration, beep"]
        System["Android and iPhone parts<br/>GPS, sound, background, camera"]
        RideUi["Booking, trip and chat screens"]
    end
    Gate["Gateway"]
    Hub["Live connection"]

    System --> Filter --> Match --> Decide --> Signals
    Saved --> Match
    Saved --> Decide
    Screens --> Saved
    Saved <-->|when online| Gate
    RideUi <-.-> Hub
    RideUi -.-> Gate

    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Screens,Filter,Match,Decide,Saved,Signals,System,Gate built
    class RideUi,Hub planned
```

The warning path never leaves the phone. Rides, chat and payments use other code, so a fault there can't stop a warning. Everyone starts as a customer, and a rider profile or a staff role adds its own screens to the same app (REQ-249).

## Inside the dashboard

The dashboard asks the server which rights the person has and shows only those pages. Settings pages are drawn from the list that each service publishes, so a new service brings its own settings without new pages.

| State | Pages |
| --- | --- |
| Built | Hole map, holes to check again, warnings, review queue, counts of rides, staff, roles, settings, requests, records of actions |
| Building | Riders and misuse, road lines |
| Planned | Tickets and emergency alerts, rider papers, live trips, prices and fees by area, ride packages, campaigns, refunds and payouts, the company account, home page cards |

## Design rules

1. **A warning never waits for the network.** The phone holds the nearby holes and decides by itself (REQ-093).
2. **Kafka is for work that can wait a moment.** It is never in the path of a warning on the phone.
3. **Safety keeps working when business stops.** Blocks, unpaid fees, a package that ended, a closed service or a full storage never switch warnings or the 999 button off (REQ-179, 182).
4. **Every company can be replaced.** Map, SMS, calls, payments and storage each have our own interface and a pretend version.
5. **Settings are data, not code.** Each one has a safe default, limits, a history and an undo.
6. **A service that needs a licence stays off** until the licence is saved (REQ-209, 363).
7. **Money and trips only move forward.** A closed trip or a booked amount is never changed. A mistake is corrected by a new entry (REQ-344).
8. **Every command can be sent twice.** It carries a number made by the sender, so a lost answer never books or charges twice (REQ-266).
9. **Each kind of data has one owner and one deletion time.**
10. **Old app versions keep working** or ask for an update (REQ-148).
11. **New services are added beside the old ones** (REQ-424).

## How later services fit in

Food, parcels and the shop come after the launch (REQ-451). They bring their own service for what is special about them, and reuse the rest unchanged.

```mermaid
flowchart LR
    Food["Food<br/>menus, orders"]
    Parcel["Parcels<br/>proof of delivery"]
    Shop["Shop<br/>goods, stock"]

    subgraph Shared["Used as they are"]
        Identity["Identity<br/>couriers and papers"]
        Tracking["Tracking<br/>live places"]
        Payments["Payments<br/>money book"]
        Talk["Talk<br/>chat and notices"]
        Support["Support<br/>tickets and complaints"]
        Live["Live<br/>warnings on the way"]
    end

    Food & Parcel & Shop -.-> Identity & Tracking & Payments & Talk & Support
    Tracking -.-> Live

    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    classDef later fill:#ffffff,stroke:#8c959f,color:#24292f,stroke-dasharray:2 3
    class Live,Identity,Payments built
    class Tracking,Talk,Support planned
    class Food,Parcel,Shop later
```

To keep this true, the shared services never name a ride in their rules. Payments books money for an **order number and a kind**, Talk opens a chat for a **subject**, and Tracking follows a **job**. A ride is the first kind.

Ride packages and campaigns are own parts inside Rides, each with its own tables, as in Accounts. When food or parcels need them too, they can move out into a service without changing the rest.

## Decided

| Topic | Decision | Requirement |
| --- | --- | --- |
| Phone apps | Android and iPhone, and every design must work for both. Android is built first until the owner decides which one opens first | REQ-107, 108 |
| Main server | ASP.NET Core Web API | REQ-426 |
| Pothole model | Python, used only for pictures, videos and the model | REQ-133, 426 |
| Structure | Microservices, so new services don't break old ones | REQ-424 |
| Messages between services | Kafka | REQ-425 |
| Map | Google Maps first. OpenStreetMap later, chosen in the settings | REQ-431 |
| Hole data | In our own database, on our own map only | REQ-432 |
| Offline | Warnings for saved holes work without internet | REQ-092, 093 |

## Not chosen yet

Hosting, the payment company, the message and call companies, the insurance company and the final pothole model. The design doesn't depend on which one is chosen. See [open decisions](planning.md#open-decisions).
