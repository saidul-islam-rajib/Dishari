# Data

Each service has its own PostgreSQL database, and only that service opens it. The pictures show the tables and the fields that explain them. Links between services are plain numbers, never database links. The marks are explained in [Architecture](../architecture.md#what-the-marks-mean).

A test fails when a built table is missing on this page.

## Accounts

**Built.**

```mermaid
erDiagram
    ride_meetings {
        uuid id PK
        uuid trip_id
        uuid customer_id
        uuid rider_id
        time began_at
        time ended_at "deleted a day later"
    }
    accounts ||--o| account_ages : has
    accounts ||--o{ agreement_answers : gives
    accounts ||--o{ memberships : "is passenger, rider"
    accounts ||--o{ sessions : opens
    accounts ||--o| staff : "may be"
    accounts ||--o| second_locks : "may be protected by"
    accounts ||--o{ quick_keys : "opened by"
    phones ||--o| quick_keys : "holds the secret half"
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
        bytes email_content "encrypted, may be empty"
        bytes email_index "protected form for search"
    }
    account_ages {
        uuid id PK
        time adult_at
        bytes guardian_index
        time guardian_agreed_at
        bool has_number
    }
    quick_keys {
        uuid id PK
        uuid account_id FK
        uuid phone_id FK
        bytes public_key "the secret half never leaves the phone"
        bytes question "random, works once"
        time question_ends_at
        time last_used_at
    }
    second_locks {
        uuid id PK
        uuid account_id FK
        bytes key_content "encrypted, for the authenticator app"
        time turned_on_at "empty until the first right code"
        string spare_code_hashes "each works once"
        long last_code_step "no code works twice"
        bytes backup_content "encrypted, may be empty"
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
    sent_messages {
        uuid id PK
        bytes contact_index "protected form for search"
        string kind "never the text or the code"
        string channel
        time sent_at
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
    blocked_contacts {
        bytes contact_index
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
        json lanes "count, width, rides"
        string name "may be empty"
        int rides
    }
    landmarks {
        uuid id PK
        string name
        float latitude
        float longitude
        int version
    }
    dangers }o--o{ road_letters : "written about in"
    road_letters {
        uuid id PK
        string office
        list holes
        uuid sent_by
        time sent_at
    }
    place_corrections {
        uuid id PK
        uuid account_id "empty once decided"
        string thing "danger, landmark, new landmark"
        uuid subject_id "empty for a new landmark"
        string name
        float latitude
        float longitude
        bool other_side
        string state "waiting, approved, refused"
        time sent_at
        uuid decided_by
    }
    ride_reports {
        uuid id PK "no rider, no place"
        date day
        text vehicle "and seat, driver or passenger"
        text phone "model only"
        int warnings
        int warned_passes "with sums of speed and slowing, also late and silent"
        int failures
    }
    judged_holes {
        uuid id PK "same as the report"
        int number "newest decision"
    }
```

## Evidence

**Built.** `training_pictures`, `road_squares`, `training_sets`, `set_pictures`, `pothole_models` and `live_changes` are **building**.

```mermaid
erDiagram
    senders ||--o{ uploads : owns
    senders ||--o{ reports : sends
    senders ||--o{ misuse_steps : gets
    senders ||--o{ wrong_warnings : says
    senders ||--o{ sudden_moves : makes
    sudden_places ||--o{ sudden_moves : gathers
    reports ||--o{ review_decisions : "judged in"
    reports |o--o{ reports : "same hole"
    reports }o--o{ uploads : shows
    uploads ||--o{ upload_parts : "comes in"
    known_holes ||--o{ uploads : "proved by"
    senders ||--o{ rides : records
    rides ||--o{ uploads : "filmed in"
    senders ||--o{ visits : makes
    visits ||--|| uploads : "proved by"
    uploads ||--o| training_pictures : teaches
    road_squares ||--o{ training_pictures : "taken in"
    training_pictures ||--o{ guide_pictures : "example in"
    training_sets ||--o{ set_pictures : holds
    training_sets ||--o{ pothole_models : taught
    pothole_models ||--o{ live_changes : "went live in"
    training_pictures ||--o{ set_pictures : "copied to"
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
        json lessons "become training pictures"
        json finds "what the model saw, become reports"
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
        int find_model "with its chance and width"
        string answer "of the person who filmed"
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
    training_pictures {
        uuid id PK "the upload"
        string origin "team, rider"
        uuid sender_id
        string state "waiting, second look, disputed, marked, unusable"
        json marking "boxes, light, weather"
        json second_marking
        uuid settled_by
        string side "learning, tuning, hidden, border"
        uuid holder_id
        time held_until
    }
    guide_pictures {
        text kind PK "a danger, a lookalike or a thing to leave out"
        uuid picture_id PK
        time added_at
    }
    training_sets {
        uuid id PK
        int number "1, 2, 3"
        json names "types and conditions"
        json counts "for each side"
        string fingerprint "no set twice"
        time made_at
    }
    live_changes {
        uuid id PK
        int order "1, 2, 3"
        string step "went live, returned, stopped"
        int number "of the model"
        uuid by
        time at
    }
    pothole_models {
        uuid id PK
        int number
        string fingerprint "no model twice"
        json facts "types, set, scores, comparison"
        uuid brought_by
        time brought_at
    }
    set_pictures {
        uuid set_id PK
        uuid picture_id PK
        uuid sender_id
        string side
        json marking "never changes"
    }
    road_squares {
        string key PK "500 m of Dhaka"
        string side "never changes"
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
    sudden_moves {
        uuid id PK
        uuid rider_id
        uuid place_id
        string kind
        time hour "no exact time"
    }
    sudden_places {
        uuid id PK
        float latitude
        float longitude
        int direction
        string state "gathering, waiting, closed"
        int riders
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
| Trip videos sent with a report, **planned** | Staff of that case only, each opening is recorded | Some days after the case is closed |
| Papers of riders and passengers, **planned** | Identity only, with its own key | When the law allows |

## Support and Talk

**Being built** in step 5: `checked_numbers`, `emergency_contacts`, `contact_asks`, `emergency_alerts`, `alert_messages`, `alert_steps`, `duty_members`, `tickets`, `ticket_messages`, `ticket_steps`, `support_members`, `support_offices`, `office_visits`, and from step 6 `share_choices`, `share_messages` and `safety_questions`. In Talk: `chats`, `chat_subjects`, `chat_messages`, `chat_wishes`, `calls`, `notices`, `notice_wishes`, `push_phones`, `lock_screens`, `news` and `seen_news`. The rest is planned, step 6. One customer and one rider have one chat for all their rides.

```mermaid
erDiagram
    tickets ||--o{ ticket_steps : "history"
    tickets ||--|{ ticket_messages : holds
    emergency_alerts ||--o{ alert_steps : "history"
    emergency_alerts ||--o{ alert_messages : "told with"
    emergency_contacts ||--o{ alert_messages : gets
    share_choices ||--o{ share_messages : "sent by"
    safety_questions |o--o| emergency_alerts : "becomes, same id"
    emergency_contacts ||--o{ share_messages : receives
    chats ||--|{ chat_subjects : "opened by a ride"
    chats ||--o{ chat_messages : holds
    chats ||--o{ calls : "called in"
    tickets {
        uuid id PK
        int number "shown to people"
        uuid account_id
        string kind
        bytes number_content "encrypted, only for a call back"
        uuid in_charge
        time answer_by
        string state "open, answered, closed"
        uuid trip_id "only for a complaint about a ride"
        string complaint "from config/ride-complaints.json"
        bool is_serious
        uuid other_id "the other person of the ride"
        bool is_second_look
        uuid decided_by
    }
    ticket_messages {
        uuid id PK
        uuid ticket_id
        uuid by
        bytes text_content "encrypted"
    }
    ticket_steps {
        uuid id PK
        uuid ticket_id
        string kind "given, passed on late, called, closed, opened again"
        uuid by
        uuid to
    }
    support_members {
        uuid id PK "the account"
        string name "shown to riders"
    }
    emergency_alerts {
        uuid id PK
        uuid account_id
        string source "button, crash, shake or secret"
        json place
        string state
    }
    alert_messages {
        uuid id PK
        uuid alert_id
        uuid contact_id
        string state "waiting, sent, by phone, failed"
    }
    emergency_contacts {
        uuid id PK
        uuid account_id
        string name
        bytes number_content "encrypted"
        string state "waiting, agreed, stopped"
        time answered_at
    }
    safety_questions {
        uuid id PK
        uuid number "one for both people"
        uuid trip_id
        uuid account_id
        bool is_customer
        string reason "LongStop or OtherRoad"
        json place
        bytes number_content "encrypted, once the phone showed it"
        timestamptz asked_at "forgotten after 90 days"
        timestamptz seen_at
        string answer "Okay or NotOkay"
        timestamptz answered_at
        bool is_settled
        bool is_closed
        int version
    }
    share_choices {
        uuid id PK "the account"
        json wish "on, every ride, hours, contacts, language"
        timestamptz chosen_at
        int version
    }
    share_messages {
        uuid id PK
        uuid account_id
        uuid trip_id
        uuid contact_id
        bytes code_content "encrypted, emptied once sent"
        string language
        timestamptz at "forgotten after 30 days"
        timestamptz settled_at
    }
    contact_asks {
        uuid id PK
        uuid account_id
        bytes number_index "keyed hash"
        bool is_stop
        time at "forgotten after 30 days"
    }
    checked_numbers {
        uuid id PK
        string kind "ambulance, police, hospital"
        string office
        string number
        string source
        string roads "roads this office looks after"
        time checked_at "empty until somebody called"
    }
    support_offices {
        uuid id PK
        string name
        string address
        json hours "day, from, to"
        date closed_on "list"
        int visits_at_once
    }
    office_visits {
        uuid id PK
        long number
        uuid office_id
        uuid account_id
        time starts_at
        bytes about_content "encrypted"
        string state "booked, cancelled, came, missed"
    }
    support_offices ||--o{ office_visits : receives
    chats {
        uuid id PK
        uuid customer_id
        uuid rider_id
        json customer "stopped at, left at, read up to"
        json rider "stopped at, left at, read up to"
        uuid active_subject_id "the ride going on"
        time last_at
        int waiting "messages without an answer"
    }
    chat_subjects {
        uuid id PK
        string kind "ride, later an order"
        uuid subject_id
        uuid chat_id
        time began_at
        time ended_at
    }
    chat_messages {
        uuid id PK "made by the phone"
        uuid chat_id
        int number "order in the chat"
        uuid subject_id
        uuid by
        bytes text_content "encrypted"
        string quick
        time sent_at
        time received_at
    }
    chat_wishes {
        uuid id PK "the account"
        bool stops_all
    }
    calls {
        uuid id PK "made by the phone"
        uuid chat_id
        int number "its place in the chat"
        uuid by
        uuid to
        string state "ringing, talking, ended, missed, declined, cancelled"
        time started_at
        time answered_at
        time ended_at
    }
    notices {
        uuid id PK
        uuid account_id
        string kind "from config/notice-kinds.json"
        string group "important, trips, updates, support, offers"
        uuid subject_id
        time due_at
        time read_at
        string push "waiting, sent, late, no phone"
    }
    notice_wishes {
        uuid id PK "the account"
        bool wants_offers
        bool wants_lock_screen
    }
    push_phones {
        uuid id PK
        uuid account_id
        string system
        bytes address_content "encrypted"
        string language
        time seen_at
    }
    lock_screens {
        uuid id PK
        uuid ride_id
        uuid account_id
        bytes address_content "encrypted"
        string step
        time arrives_at
    }
    news {
        uuid id PK
        string group
        json texts "title and text for each language"
        time until
        time stopped_at
        uuid by
    }
    news ||--o{ seen_news : "opened by"
    seen_news {
        uuid id PK
        uuid news_id
        uuid account_id
    }
```

## Identity

**Being built** in step 6: `vehicle_rules`, `people`, `rider_profiles`, `vehicles`, `papers`, `paper_pictures`, `work_photos`. The rest is planned. The unique `held_number` stops one National ID from being used by two accounts.

```mermaid
erDiagram
    vehicle_rules {
        uuid id PK
        string vehicle UK
        bool is_offered
        json papers "kind, needed from which day"
        int version
    }
    people ||--o{ papers : shows
    people ||--o| rider_profiles : opens
    people {
        uuid id PK "the account"
        bytes name_content "encrypted"
        bool is_woman "from the National ID, may be empty"
        jsonb standing "what other services were told"
        int version
    }
    rider_profiles ||--o{ vehicles : rides
    vehicles ||--o{ papers : has
    rider_profiles {
        uuid id PK "the account"
        string city
        string state "open, waiting, refused, approved, stopped"
        uuid vehicle_in_use
        jsonb standing "what other services were told"
        timestamp standing_at "when it was last looked at"
        int version
    }
    papers ||--|{ paper_pictures : shows
    papers {
        uuid id PK
        uuid account_id
        uuid vehicle_id
        string kind
        string state "given, waiting, accepted, refused, replaced"
        bytes number_content "encrypted"
        bytes number_index "protected form of the number"
        bytes held_number UK "only of an accepted paper"
        date last_day
        string refusal_reason
    }
    paper_pictures {
        uuid id PK
        uuid account_id
        uuid paper_id
        bool is_for_work "photo before work, deleted after the decision"
        bytes content "encrypted"
        time kept_at
    }
    rider_profiles ||--o| work_photos : "shows before work"
    work_photos {
        uuid id PK "the account"
        string state "none, waiting, refused, accepted"
        date good_until "no new trips after this day"
        uuid picture_id "only while waiting"
        time agreed_at
        string off_reason "why the team asks for no photo"
    }
    vehicles {
        uuid id PK
        uuid account_id
        string kind "Motorbike, Cng, Car"
        bytes plate_content "encrypted"
        bytes plate_index "protected form of the plate"
    }
    company_services {
        uuid id PK
        string service UK
        jsonb licence "number, who gave it, first and last day"
        bool is_on
        int version
    }
```

## Rides and Tracking

**Being built** in step 6: `ride_areas`, `known_licences`, `price_rules`, `fixed_prices`, `quotes`, `riders`, `risk_notices`, `trips`, `customers`, `check_cases`, `offers`, `avoidances`, `street_codes`, `ratings`, `fines`, `fine_credits`, `cancel_records`, `pauses` and, in Tracking, `meetings`, `path_parts` and `trip_shares`. The rest is planned, for steps 6 and 8.

```mermaid
erDiagram
    ride_areas {
        uuid id PK
        string name
        jsonb corners "the border"
        jsonb kinds "which vehicles are open here"
        jsonb hours "empty means always"
        jsonb pause "what riders are told, and until when"
        int version
    }
    known_licences {
        uuid id PK
        string service UK
        bool is_open
        date good_until
        int version "of the last message from Identity"
    }
    quotes ||--o| trips : becomes
    trips ||--o{ offers : "offered in"
    trips ||--|{ trip_stops : visits
    trips ||--o{ fines : carries
    fines ||--o{ fine_credits : "paid on to"
    trips ||--o{ cancel_records : "cancelled in"
    trips ||--o{ trip_changes : "history"
    trips ||--o{ ratings : "rated in"
    trips ||--o| receipts : gives
    ride_areas ||--o{ price_rules : has
    price_rules ||--o{ quotes : makes
    fee_rules ||--o{ quotes : "frozen in"
    fines {
        uuid id PK "the number of the cancel"
        uuid account_id
        string person
        uuid trip_id "the cancelled ride"
        bigint paisa "frozen"
        jsonb gift "who gets the share"
        string state
        uuid carried_by "the ride that takes it"
        jsonb question "words, answer and time"
    }
    fine_credits {
        uuid id PK
        uuid account_id
        uuid fine_id
        string reason
        bigint paisa
        bool is_advance
        string state
        uuid carried_by
    }
    cancel_records {
        uuid id PK
        uuid trip_id
        string by
        string reason
        string cause
        uuid counts_for "for the pause"
        bool needs_look
        jsonb decision
    }
    pauses {
        uuid id PK "the account"
        timestamp given_at
        timestamp until
        int times
    }
    trips {
        uuid id PK "made by the phone"
        uuid customer_id "empty after the account is closed"
        uuid quote_id UK
        string state
        jsonb plan "places, way, price parts and fee, frozen"
        jsonb wishes
        jsonb hints "why it takes long"
        string pay_way
        uuid rider_id "from the accept"
        timestamp accepted_at
        timestamp expected_at
        int pickup_metres
        timestamp rematch_at "when a closer rider is looked for"
        timestamp arrived_at
        timestamp started_at
        int wrong_codes
        int new_codes
        int riders "how many had this booking"
        jsonb change "asked by the customer, answered by the rider"
        int changes
        timestamp free_until "a cancel is free until then"
        jsonb approach "what the rider is doing, no place"
        jsonb extras "fines and money off on this ride"
        jsonb cancel_answers "the fine shown before a cancel"
        jsonb cancels "who, why and the frozen fine"
        jsonb ending "reason, place, fair price and fee"
        timestamp rider_got_cash_at
        timestamp customer_paid_at
        jsonb traveller "encrypted name and number of another person"
        bytes code_content "encrypted"
        timestamp booked_at
        timestamp search_until
        timestamp closed_at
        jsonb steps "every change with its time and person"
        int version
    }
    customers {
        uuid id PK "the account"
        bool is_checked
        bool is_woman "only from the National ID"
        int check_version
        int rides
        int version
    }
    check_cases {
        uuid id PK
        jsonb rule "hours, least price, rides below"
        int version
    }
    price_rules {
        uuid id PK
        uuid area_id
        string kind "one rule for each vehicle in an area"
        jsonb details "start, km, minute, least, quick, saver, busy hours, tolls"
        jsonb busy "extra price set by the team, with its end"
        int version
    }
    riders {
        uuid id PK "the account"
        jsonb standing "what Identity said: may ride, vehicle, last day"
        jsonb choices "rides, cheaper rides, only women"
        jsonb home "where the rider heads, and rides home of the day"
        bool is_online
        uuid phone_session "the phone that is online"
        timestamp online_since
        timestamp seen_at
        timestamp offline_since
        interval worked_before
        int version
    }
    risk_notices {
        uuid id PK
        string text "shown before the rider accepts"
        jsonb corners
        timestamp until
    }
    fixed_prices {
        uuid id PK
        string name
        string kind
        jsonb area "the border on one side"
        jsonb special "the border of the airport"
        long paisa
        int version
    }
    quotes {
        uuid id PK
        uuid account_id
        jsonb content "places, ways, choices with every price part and our fee"
        timestamp made_at
        timestamp valid_until "deleted one day later"
    }
    street_codes {
        uuid id PK "the rider"
        string code "shown to a customer on the street"
        timestamp good_until
    }
    offers {
        uuid id PK
        uuid trip_id "one waiting offer for each trip"
        uuid rider_id "one waiting offer for each rider"
        int metres "to the pickup"
        int seconds
        timestamp sent_at
        timestamp ends_at
        string state "waiting, accepted, refused, silent, withdrawn"
    }
    ratings {
        uuid id PK
        uuid trip_id UK "with about"
        uuid by_id "empty after that account is deleted"
        uuid about_id
        string about "Customer or Rider"
        int stars
        list choices "from config/rating-choices.json"
        string state "counted, not their fault, waiting, left out"
        bool needs_look
        time shows_at
    }
    fee_rules {
        uuid id PK
        string kind "cut, fixed, none, discount"
        string scope "all, area, group, rider"
        time starts_at
        time ends_at
    }
    avoidances {
        uuid id PK
        uuid account_id UK "with the other person"
        uuid other_id
        timestamp at
    }
    saved_places {
        uuid id PK
        uuid account_id
        string kind "home, office, parking, own"
        bytes place "encrypted"
    }
    profiles {
        uuid account_id PK
        string side "rider or customer"
        float rating
        int trips
        int metres
    }
    receipts {
        uuid trip_id PK
        json price_parts
        int metres
        int seconds
        json warnings "correct, wrong, missed, silent, unchecked"
        string payment_state
    }
```

Ride packages and campaigns are own parts of Rides, step 7:

```mermaid
erDiagram
    packages ||--o{ passes : "bought as"
    passes ||--o{ pass_uses : "used by"
    trips |o--o| pass_uses : takes
    campaigns ||--o{ campaign_uses : gives
    trips |o--o| campaign_uses : gets
    trips |o--o{ point_entries : gives
    free_days |o--o| point_entries : takes
    packages {
        uuid id PK
        string measure "days, hours, km"
        int amount
        long price_paisa
        bool on
    }
    passes {
        uuid id PK "made by the phone"
        uuid rider_id
        json frozen "measure, amount, price"
        string state "waiting, active, ended, refused"
        time ends_at
        int metres_left
    }
    pass_uses {
        uuid trip_id PK "one use for each trip"
        uuid pass_id FK
        int metres
    }
    campaigns {
        uuid id PK
        string city
        json hours_and_vehicles
        json value_and_limits
        date starts_on
        date ends_on
        long budget_paisa
        long reserved_paisa
        long used_paisa
        int version
    }
    campaign_uses {
        uuid trip_id PK "one use for each trip"
        uuid campaign_id FK
        uuid passenger_id
        long paisa
        string state "reserved, used, given back"
    }
    point_entries {
        uuid subject_id PK "trip, free day or reward"
        string kind PK "earned, taken back, spent"
        uuid account_id
        string side "customer or rider"
        int points "plus or minus"
    }
    free_days {
        uuid id PK "made by the phone"
        uuid account_id
        time ends_at
    }
```

[Changing and cancelling](cancelling.md) adds these to Rides:

```mermaid
erDiagram
    offers ||--o| fines : "may end in"
    trips ||--o{ cancels : "ended by"
    trips ||--o{ change_asks : "changed by"
    trips |o--o{ fines : carries
    fines ||--o| ride_credits : "passed on as"
    cancels {
        uuid id PK
        uuid trip_id FK
        uuid by_account
        string reason
        json shown "fault and amount that the person saw"
        bool counts "for a pause"
        time at
    }
    fines {
        uuid id PK
        uuid offer_id UK "one fine for each accepted offer"
        uuid account_id
        string side "customer or rider"
        long paisa "frozen"
        uuid goes_to
        long share_paisa "frozen"
        uuid on_trip_id "one living ride"
        string state "open, on trip, taken, questioned, removed, paid back"
    }
    ride_credits {
        uuid fine_id PK
        uuid account_id
        long paisa
        string state "waiting, ready, on trip, used"
    }
    change_asks {
        uuid id PK
        uuid trip_id FK
        json route_and_price "before and after"
        string answers "passenger and rider"
        time ends_at
    }
    ride_pauses {
        uuid id PK
        uuid account_id
        time starts_at
        time ends_at
    }
```

The [features approved on 30 December](more-features.md) add these to Rides:

```mermaid
erDiagram
    pickup_points ||--o{ pickup_pictures : "shown by"
    price_locks ||--o{ price_lock_uses : "used by"
    trips |o--o| price_lock_uses : takes
    airport_lines ||--o{ line_places : has
    trips |o--o| line_places : "gives a return"
    school_plans ||--|{ school_rides : plans
    trips |o--o| school_rides : "driven as"
    risk_areas {
        uuid id PK
        string reason
        date ends_on
    }
    check_cases {
        uuid id PK
        json conditions
        string reason
        bool on
    }
    fixed_prices {
        uuid id PK
        uuid area_id
        uuid airport_id
        long price_paisa
    }
    pickup_pictures {
        uuid id PK
        uuid point_id FK
        int position
        string file
    }
    price_locks {
        uuid id PK "made by the phone"
        uuid account_id
        json frozen "route, hour, top price, limits"
        string state "waiting, active, ended, refused"
        time ends_at
    }
    price_lock_uses {
        uuid trip_id PK "one use for each trip"
        uuid lock_id FK
        long company_paisa
    }
    line_places {
        uuid id PK
        uuid rider_id
        uuid return_trip_id UK "one return for each trip"
        time joined_at
    }
    school_plans {
        uuid id PK "made by the phone"
        uuid guardian_id
        bytes child "encrypted"
        uuid consent_id
        string state "waiting, active, stopped, ended"
    }
    school_rides {
        uuid id PK
        uuid trip_id UK
        time planned_at
        string state "planned, driven, given back"
    }
```

Live adds `road_places` for fuel, parking and repair shops. A shake or a secret signal adds only a new source to the alerts of Support.

| Tracking keeps | Where | Deleted |
| --- | --- | --- |
| Newest place of riders who wait for a booking | Redis `places`, by small areas. Built | After 30 seconds without news, or when they go offline |
| Newest place of each active ride for people nearby, without a person | Redis, by small areas | After some seconds |
| Newest place of the passenger and the rider of an accepted trip, for each other | Redis. Built | 10 minutes after the last news. After 30 seconds it is shown as old. The passenger's ends when the trip starts |
| Road to the pickup, distance left and state of an accepted trip | Redis. Built | When the trip starts, ends or gets a new rider, at the latest 10 minutes after the last news |
| `meetings`, who may see whom during a trip, without a place | PostgreSQL. Built | 7 days after the last news of the trip |
| Groups of friends, and the newest place of each member | Redis | With the end of the ride |
| `path_parts`, the path of a trip, opened only with a right and a reason | PostgreSQL. The newest points wait in Redis. Built | After the set days, 400 at first |
| `trip_shares`, links for family and friends, only the hash of the code | PostgreSQL. Built | With the end of the trip |
| Newest place of each [bike with a tracker](bike-tracker.md) | PostgreSQL, in `trackers` | When the tracker is removed |
| Visits and counts for [visited places](visited-places.md) | PostgreSQL | Visits after the set days, counts when the rider deletes them |

```mermaid
erDiagram
    meetings {
        uuid id PK "the trip"
        uuid customer_id
        uuid rider_id "empty while a rider is searched"
        string state "Searching, Coming, Riding or Ended"
        timestamptz last_news_at
    }
    meetings ||--o{ path_parts : "rode along"
    meetings ||--o{ trip_shares : "shown through"
    path_parts {
        uuid id PK
        uuid trip_id
        uuid customer_id
        uuid rider_id
        json points "place, accuracy, time"
        timestamptz saved_at
    }
    trip_shares {
        uuid id PK
        uuid trip_id
        uuid account_id "who made the link"
        bytes code_hash UK
        timestamptz created_at
        timestamptz seen_at
        int version
    }
    tracker_models ||--o{ trackers : "kind of"
    trackers ||--o{ tracker_places : sends
    trackers ||--o{ tracker_shares : "shown through"
    trackers ||--o{ tracker_notices : gives
    trackers ||--o{ stolen_cases : "marked in"
    tracker_models {
        uuid id PK
        string name
        json setup_texts
        json can_report "key, power, motion"
        bool on
    }
    trackers {
        uuid id PK
        uuid account_id
        bytes device_number "encrypted"
        bytes device_index UK "keyed hash, one living owner"
        string bike_name
        string state "adding, riding, parked, moved, stolen"
        time parked_at
        json newest_place "with the tracker's own time"
    }
    tracker_places {
        uuid tracker_id PK
        time sent_at PK
        json place
        bool doubtful
    }
    tracker_shares {
        uuid id PK
        uuid tracker_id FK
        time ends_at
    }
    tracker_notices {
        uuid id PK
        uuid tracker_id FK
        string kind "moved, power, battery, silent, well again"
        time at
    }
    stolen_cases {
        uuid id PK
        uuid tracker_id FK
        time opened_at
        time closed_at
    }
```

`tracker_places` are deleted after the set days, except from the time when a stolen case opened until it is closed.

```mermaid
erDiagram
    border_versions ||--o{ areas : contains
    areas ||--o{ areas : "district of"
    areas ||--o{ area_visits : "visited in"
    areas ||--o{ area_counts : "counted in"
    border_versions {
        uuid id PK
        date starts_on
        string source_and_licence
    }
    areas {
        uuid id PK
        uuid version_id FK
        string official_code
        string name "Bangla and English"
        string kind "district, thana"
        geometry border
    }
    area_visits {
        uuid id PK
        uuid account_id
        uuid area_id FK
        string ride_key "the same ride counts once"
        time started_at
        time ended_at
    }
    area_counts {
        uuid account_id PK
        uuid area_id PK
        date month PK
        int visits
    }
    square_counts {
        uuid account_id PK
        long square PK
        date month PK
        int rides
    }
```

## Payments

**Building**, step 7.

```mermaid
erDiagram
    bookings ||--|{ booking_lines : "adds up to zero"
    charges ||--o{ charge_tries : "paid by one of"
    charge_tries ||--o| bookings : books
    refunds ||--o{ bookings : books
    payouts ||--o{ bookings : books
    charges ||--o{ refunds : "paid back by"
    finished_orders ||--o{ payer_fines : collects
    finished_orders ||--o| bookings : books
    payouts ||--o{ finished_orders : pays
    payouts ||--o{ payer_fines : "pays shares"
    payout_places ||--o{ payouts : "sent to"
    company_accounts ||--o| transfers : "tested by"
    payouts ||--o| transfers : "sent by"
    refunds ||--o| transfers : "sent by"
    bookings {
        uuid id PK
        string subject_kind UK "trip, pass, price lock, school plan, fine, charge, payout, refund"
        uuid subject_id UK
        string kind UK
        time booked_at
    }
    booking_lines {
        uuid booking_id PK
        int number PK
        string purpose "see the table below"
        uuid owner "person or campaign"
        long paisa "plus or minus"
    }
    charges {
        uuid id PK
        string kind UK "trip, pass, price lock, school plan, fee owed"
        uuid order_id UK
        uuid payer_id UK
        long paisa
        string state "open, paid, expired, withdrawn"
        time last_moment
    }
    charge_tries {
        uuid id PK "sent to the company as its number"
        uuid charge_id FK
        string way "bKash, Nagad, card, bank"
        string state "started, waiting, paid, refused, left"
        string company_number UK
        string reference UK "only for a bank transfer by hand"
        long received
        time next_at "when we ask again"
    }
    refunds {
        uuid id PK
        string kind
        uuid order_id
        uuid person_id
        uuid charge_id "empty when it was paid in cash"
        long paisa
        string cause "paid twice, late, too much, wrong amount, withdrawn, not real, decided"
        string route "company, by hand from the bank, to the place for payouts"
        string state "approval, sending, sent, moved to payouts, stopped"
        uuid asked_by
        uuid decided_by "somebody else"
    }
    payouts {
        uuid id PK
        uuid account_id "one living payout for each person"
        long paisa
        string state "approval, sending, sent, refused, stopped"
        uuid place_id FK
        uuid decided_by "somebody else"
    }
    payout_places {
        uuid id PK
        uuid account_id
        string way "bKash, Nagad, bank"
        bytes content "encrypted, deleted when it ends"
        time usable_at "a day after it was added"
        string ending "replaced, removed, refused, closed"
    }
    payout_days {
        date day PK
        time run_at
    }
    company_accounts {
        uuid id PK
        bytes content "encrypted"
        string state "asked, testing, in use, old, refused, failed"
        uuid asked_by
        uuid decided_by "somebody else"
    }
    transfers {
        uuid id PK "sent to the company as its number"
        string kind "test, payout, refund"
        uuid subject_id
        long paisa
        bytes receiver "encrypted, deleted when it is over"
        string company_number UK
        string state "ready, sending, sent, refused"
    }
    bank_lines {
        uuid id PK
        string bank_number UK
        date day
        long paisa "minus when it went out"
        string state "open, used, set aside"
        uuid subject_id "what it paid"
        string note UK "number of the settlement, if it is one"
    }
    closed_accounts {
        uuid id PK "the account"
        timestamp closed_at
        timestamp ended_at "last money paid, number deleted"
    }
    checked_days {
        date day PK
        int payments
        int differences
    }
    differences {
        uuid id PK
        date day
        string kind "missing in the book, at the company or at the bank, or another amount"
        string reference UK
        long book_paisa
        long other_paisa
        string reason "why the team closed it"
        uuid closed_by
    }
    money_stands {
        uuid id PK
        bool is_low "one row, so that the team hears a change once"
    }
    finished_orders {
        uuid id PK
        string kind UK
        uuid order_id UK
        uuid earner_id
        uuid payer_id
        long price "with our part, our cut, tip and money off beside it"
        long fines_paisa
        string check "none, waiting, cleared, refused"
        time booked_at "when paid and checked"
        uuid payout_id FK
    }
    payer_fines {
        uuid id PK "number of the fine"
        uuid order_id FK "the trip that took it"
        long paisa
        uuid goes_to "who lost time"
        long share_paisa
    }
    earner_fines {
        uuid id PK "number of the fine"
        uuid earner_id
        long paisa
        string state "open, taken, removed, paid back"
    }
    debt_stands {
        uuid id PK "account"
        bool is_over "at or over the limit"
        time changed_at
    }
    saved_cards {
        uuid id PK
        uuid account_id
        bytes code_content "the company's code, encrypted"
        string last_digits
        time removed_at "the row goes when the company has forgotten it too"
    }
    daily_checks {
        date day PK
        int differences
    }
```

`pretend_payments` belongs to the pretend payment company and stays empty in the real system.

Money is a whole number of paisa, never a number with a decimal point. Rows of `bookings` and `booking_lines` can only be added, and the database refuses a booking whose lines don't add up to zero.

| Purpose | Holds |
| --- | --- |
| Company account | What the bank account should show |
| On the way | Money between the payment company and the bank |
| Orders | What customers paid for orders, until the order is finished |
| Owed to a person | Company's part of free and discounted trips, digital fares and tips |
| Owed by a person | Our cut from cash trips |
| Payouts | Money that was promised to a person and has not arrived yet |
| Package sales, cuts | What we earned |
| Fines | Fines that were taken, until their share is passed on |
| Campaign cost | What discounts, free rides and rewards cost, for each campaign |
| Goodwill | Refunds that the company pays, because the rider keeps the money |
| Company charges | What the payment company and the bank take |
| Own money | What the owners put into the account |

| Event | Credit | Debit |
| --- | --- | --- |
| Package of Tk 500 paid | Package sales | On the way |
| Package of Tk 500 paid through the bank | Package sales | Company account |
| Free trip of Tk 200 | Owed to the rider | Campaign cost |
| Cash trip with a cut of Tk 20 | Cuts | Owed by the rider |
| Fees taken off before a payout | Owed by the rider 20 | Owed to the rider 20 |
| Payout of Tk 180 after that cut | Payouts | Owed to the rider |
| The payout has arrived | On the way | Payouts |
| Fine of Tk 20 in a cash trip, with a share of Tk 20 | Owed to the person who lost time | Owed by the rider who took the cash |
| Fine of a rider | Fines | Owed to the rider |
| Payment company settles | On the way | Company account |

Each row is one booking whose two sides are equal.
