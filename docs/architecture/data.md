# Data

Each service has its own PostgreSQL database, and only that service opens it. The pictures show the tables and the fields that explain them. Links between services are plain numbers, never database links. The marks are explained in [Architecture](../architecture.md#what-the-marks-mean).

A test fails when a built table is missing on this page.

## Accounts

**Built.** `blocked_numbers` is **building**.

```mermaid
erDiagram
    accounts ||--o| account_ages : has
    accounts ||--o{ agreement_answers : gives
    accounts ||--o{ memberships : "is passenger, rider"
    accounts ||--o{ sessions : opens
    accounts ||--o| staff : "may be"
    accounts ||--o{ role_grants : holds
    accounts |o--o{ recoveries : "asks back"
    roles ||--o{ role_grants : "given in"
    phones ||--o{ code_requests : asks
    phones |o--o{ sessions : "used in"
    phones ||--o{ recoveries : "sent from"
    settings ||--o{ setting_changes : "history"
    accounts {
        uuid id PK
        string name
        bytes number_content "encrypted"
        bytes number_index "protected form for search"
    }
    account_ages {
        uuid id PK
        time adult_at
        bytes guardian_index
        time guardian_agreed_at
    }
    phones {
        uuid id PK
        uuid install_id "random"
        string system
        string app_version
    }
    sessions {
        uuid id PK
        uuid account_id FK
        uuid phone_id FK
        string acting_as
        time ended_at
    }
    memberships {
        uuid id PK
        string type
        string state
    }
    staff {
        uuid id PK
        string password_hash
        bytes second_step_secret
        string state
    }
    settings {
        uuid id PK
        string service
        string key
        string value
        int version
    }
    audit_records {
        uuid id PK
        uuid by
        string action
        string target
        string reason
    }
    blocked_numbers {
        bytes number_index
        uuid account_id
    }
```

| Other tables | Use |
| --- | --- |
| `declared_permissions`, `rights_stamps` | Rights that each service has published, and the version sent to all |
| `open_iddict_applications`, `open_iddict_authorizations`, `open_iddict_scopes`, `open_iddict_tokens` | Tokens, kept by the sign-in library |

## Live

**Built.** `danger_doubts` is **building**.

```mermaid
erDiagram
    danger_types ||--o{ dangers : "kind of"
    dangers ||--o{ danger_changes : "history"
    dangers ||--o{ danger_doubts : "called wrong"
    road_rides }o--o{ road_lines : teaches
    dangers {
        uuid id PK
        string type
        float latitude
        float longitude
        string state
        json facts "road, direction, size, level, source"
        time confirmed_at
        time ends_at
        int version
    }
    danger_changes {
        uuid danger_id PK
        int version PK
        string kind
        uuid changed_by
        string reason
    }
    danger_types {
        uuid id PK
        string key
        bool on
        int ends_after_minutes
        int recheck_after_hours
    }
    danger_doubts {
        uuid danger_id PK
        uuid doubt_id PK
        time warned_at
    }
    conditions {
        uuid id PK
        string key "rain, fog"
        time ends_at
    }
    road_lines {
        uuid id PK
        string road
        string height
        json points
        int rides
    }
    ride_reports {
        uuid id PK "no rider, no place"
        date day
        int warnings
        int failures
    }
    judged_holes {
        uuid id PK "same as the report"
        int number "newest decision"
    }
```

## Evidence

**Built.** `misuse_steps` and `wrong_warnings` are **building**.

```mermaid
erDiagram
    senders ||--o{ uploads : owns
    senders ||--o{ reports : sends
    senders ||--o{ misuse_steps : gets
    senders ||--o{ wrong_warnings : says
    reports ||--o{ review_decisions : "judged in"
    reports |o--o{ reports : "same hole"
    reports }o--o{ uploads : shows
    uploads ||--o{ upload_parts : "comes in"
    known_holes ||--o{ uploads : "proved by"
    senders ||--o{ rides : records
    rides ||--o{ uploads : "filmed in"
    senders ||--o{ visits : makes
    visits ||--|| uploads : "proved by"
    staff_viewers ||--o{ viewed_files : opens
    senders {
        uuid account_id PK
        time adult_at
        bool has_guardian
        bool trusted
    }
    uploads {
        uuid id PK
        uuid owner_id
        string state "open, received, checked, locked, deleted"
        string storage_name
        uuid proves_hole_id
        float lock_score
        time deleted_at
    }
    rides {
        uuid id PK
        uuid collector_id FK
        time started_at
        json points "place, time, speed"
        json bumps "become reports"
    }
    visits {
        uuid id PK
        uuid visitor_id FK
        uuid hole_id
        string result
        uuid file_id FK "live photo"
        time proven_at
    }
    reports {
        uuid id PK "becomes the hole"
        uuid reporter_id
        json sighting "type, place, time"
        string state
        uuid lead_id FK
        uuid holder_id
        time held_until
    }
    review_decisions {
        uuid report_id PK
        int number PK
        string kind
        uuid reviewer_id
        bool is_second_look
        time undone_at
    }
    misuse_steps {
        uuid id PK
        uuid account_id
        string kind
        string scope
        time ends_at
        time lifted_at
    }
    wrong_warnings {
        uuid id PK
        uuid hole_id
        uuid rider_id
    }
    known_holes {
        uuid hole_id PK
        int version
    }
```

## Copies that several services keep

**Built.** They are filled from [messages](messages.md), so a service goes on when Accounts is off.

| Table | In | Holds |
| --- | --- | --- |
| `known_settings` | Live, Evidence | Values of the service's own and shared settings |
| `known_rights` | Live, Evidence | Which staff account has which right |
| `ended_sessions` | Live, Evidence | Sessions that must be refused although their token still lives |

Each database also has a `messaging` part for the outbox and inbox.

## Files

| Place | Who opens it | Deleted |
| --- | --- | --- |
| Incoming, first copies | Vision and Evidence only, no person | After 7 days |
| Checked, blurred copies | Reviewers and the sender, through Evidence | After 30 days, or with the hole they prove |
| Locked | Nobody. A legal process decides | By that process |
| Rider papers, **planned** | Drivers only, with its own key | When the law allows |

## Support and Talk

**Planned**, steps 5 and 6.

```mermaid
erDiagram
    tickets ||--o{ ticket_steps : "history"
    emergency_alerts ||--o{ alert_steps : "history"
    emergency_contacts }o--o{ emergency_alerts : "told in"
    chats ||--|{ chat_members : has
    chats ||--o{ chat_messages : holds
    chats ||--o{ calls : "called in"
    tickets {
        uuid id PK
        string kind
        uuid subject_id "trip or payment"
        uuid person_in_charge
        time answer_by
        string state
    }
    emergency_alerts {
        uuid id PK
        uuid account_id
        string source "button or crash"
        json place
        string state
    }
    emergency_contacts {
        uuid id PK
        uuid account_id
        bytes number "encrypted"
        time agreed_at
    }
    checked_numbers {
        uuid id PK
        string office
        string number
        string source
        date checked_on
    }
    chats {
        uuid id PK
        string subject_kind
        uuid subject_id
        time opened_at
    }
    chat_members {
        uuid chat_id PK
        uuid account_id PK
        time stopped_at
    }
    calls {
        uuid id PK
        time started_at
        int seconds
    }
    notices {
        uuid id PK
        uuid account_id
        string kind "trip, safety, advert"
        time read_at
    }
```

## Drivers

**Planned**, step 6.

```mermaid
erDiagram
    drivers ||--o{ papers : shows
    drivers }o--o{ vehicles : rides
    vehicles ||--o{ papers : has
    drivers ||--o{ driver_checks : "judged in"
    drivers {
        uuid account_id PK
        string state
        time lesson_passed_at
    }
    papers {
        uuid id PK
        string kind
        bytes content "encrypted"
        date ends_on
        string state
    }
    vehicles {
        uuid id PK
        string kind "bike, car, CNG"
        string plate
        int seats
    }
    company_licences {
        uuid id PK
        string service
        date ends_on
    }
```

## Rides and Tracking

**Planned**, steps 6 and 8.

```mermaid
erDiagram
    quotes ||--o| trips : becomes
    trips ||--o{ offers : "offered in"
    trips ||--|{ trip_stops : visits
    trips ||--o{ trip_changes : "history"
    trips ||--o{ ratings : "rated in"
    trips ||--o| receipts : gives
    service_areas ||--o{ price_rules : has
    price_rules ||--o{ quotes : makes
    fee_rules ||--o{ quotes : "frozen in"
    trips {
        uuid id PK
        uuid passenger_id
        uuid rider_id
        string vehicle_kind
        string state
        bytes trip_code
        int version
    }
    quotes {
        uuid id PK
        json price_parts
        json fee
        time valid_until
    }
    offers {
        uuid id PK
        uuid rider_id
        string answer
        time ends_at
    }
    ratings {
        uuid trip_id PK
        uuid by_account PK
        int stars
        string reason
    }
    fee_rules {
        uuid id PK
        string kind "cut, fixed, none, discount"
        string scope "all, area, group, rider"
        time starts_at
        time ends_at
    }
    avoided_people {
        uuid account_id PK
        uuid other_id PK
    }
```

| Tracking keeps | Where | Deleted |
| --- | --- | --- |
| Newest place of each online rider and vehicle | Redis, by small areas | After some minutes |
| `trip_paths`, the path of a trip | PostgreSQL with PostGIS | When neither the law nor a complaint needs it |
| `trip_shares`, links for family and friends | PostgreSQL | With the end of the trip |

## Payments

**Planned**, step 7.

```mermaid
erDiagram
    money_accounts ||--o{ entries : "booked on"
    bookings ||--|{ entries : "adds up to zero"
    charges ||--o{ bookings : books
    refunds ||--o{ bookings : books
    payouts ||--o{ bookings : books
    charges ||--o{ refunds : "paid back by"
    money_accounts {
        uuid id PK
        string owner_kind "rider, passenger, company"
        uuid owner_id
        string purpose "earned, owed, fees"
    }
    bookings {
        uuid id PK
        string subject_kind "ride"
        uuid subject_id
        time booked_at
    }
    entries {
        uuid booking_id PK
        int line PK
        uuid account_id FK
        long paisa "plus or minus"
    }
    charges {
        uuid id PK
        string way "cash, bKash, card"
        string company_number
        string state "waiting, paid, refused"
    }
    refunds {
        uuid id PK
        uuid asked_by
        uuid approved_by
        string state
    }
    payouts {
        uuid id PK
        uuid rider_id
        string state
    }
    daily_checks {
        date day PK
        int differences
    }
```

Money is a whole number of paisa, never a number with a decimal point.
