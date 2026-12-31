# Messages

Services tell each other what happened through Kafka. The marks are explained in [Architecture](../architecture.md#what-the-marks-mean).

## Rules

- Each service has one topic, `{service}.events`. Building blocks used by all have their own: `settings.events` and `access.events`, where any service announces its settings, rights and actions. Accounts' own decisions (changed staff rights, changed setting values, closed sessions) go instead on `accounts-decisions.events`, which only Accounts writes, so a broken service cannot forge one; it is keyed by account so a person's decisions keep their order. Signals of bike trackers have `tracker.signals`. A service that sells something tells Payments on `orders.events`, in words that fit any order and not only a trip.
- The key is the number of the thing that changed, so its messages stay in order.
- A message states a fact in the past, and holds only what others need. It never holds a phone number, a name, a message text or a paper.
- A new field may be added. A field is never renamed or removed. A change that breaks readers gets a new message name.
- Messages arrive at least once. The inbox drops a repeated one, and a version inside the message drops an old one.
- A message that fails several times is set aside, and monitoring shows it.

A test fails when a message in the code is missing on this page.

## Built and building

```mermaid
flowchart LR
    A["Accounts"]
    L["Live"]
    E["Evidence"]
    V["Vision"]
    A -->|age, account deleted,<br/>settings, rights, sessions| E
    A -->|settings, rights, sessions| L
    E -->|file received| V
    V -->|checked, refused, locked| E
    E -->|hole decided, warning doubted| L
    L -->|hole state| E
    E -->|rider blocked, actions| A
    L -->|actions| A

    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    class A,L,E,V built
```

| Message | Topic | Sent by | Read by | State |
| --- | --- | --- | --- | --- |
| `SettingsDeclared` | settings.events | Every service at start | Accounts | Built |
| `SettingValueChanged` | accounts-decisions.events | Accounts | Live, Evidence | Built |
| `RightsDeclared` | access.events | Live, Evidence at start | Accounts | Built |
| `StaffRightsChanged` | accounts-decisions.events | Accounts | Live, Evidence | Built |
| `SessionClosed` | accounts-decisions.events | Accounts | Live, Evidence | Built |
| `ActionRecorded` | access.events | Live, Evidence | Accounts | Built |
| `CodeSendingAsked` | accounts.events | Accounts | Accounts | Built |
| `RecoveryNoticeAsked` | accounts.events | Accounts | Accounts | Built |
| `AgeChanged` | accounts.events | Accounts | Evidence | Built |
| `AccountDeleted` | accounts.events | Accounts | Evidence, Live, Support, later every service | Built |
| `ConsentChanged` | accounts.events | Accounts | Nobody yet | Built |
| `MembershipChanged` | accounts.events | Accounts | Nobody yet, later for Talk | Built |
| `BlockedContactUsed` | accounts.events | Accounts | Evidence | Building |
| `FileReceived` | evidence.events | Evidence | Vision | Built |
| `HoleDecided` | evidence.events | Evidence | Live | Built |
| `RiderBlockChanged` | evidence.events | Evidence | Accounts | Building |
| `HoleVisited` | evidence.events | Evidence | Live | Building |
| `PicturesWanted` | evidence.events | Evidence | Vision | Building |
| `LookWanted` | evidence.events | Evidence | Vision | Building |
| `WarningDoubted` | evidence.events | Evidence | Live | Building |
| `FileChecked` | vision.events | Vision | Evidence | Built |
| `PicturesCut` | vision.events | Vision | Evidence | Building |
| `FilmLooked` | vision.events | Vision | Evidence | Building |
| `FileRefused` | vision.events | Vision | Evidence | Built |
| `FileLocked` | vision.events | Vision | Evidence | Built |
| `EmergencyAlertRaised` | support.events | Support | Talk, later | Building |
| `AlertMessageAsked` | support.events | Support | Support | Building |
| `TripShareWanted` | support.events | Support | Tracking | Building |
| `ShareMessageAsked` | support.events | Support | Support | Building |
| `ContactCodeAsked` | support.events | Support | Support | Building |
| `DutyWarningAsked` | support.events | Support | Support | Building |
| `HoleStateChanged` | live.events | Live | Evidence | Built |
| `RiderProfileChanged` | identity.events | Identity | Accounts, Rides; Tracking and Talk later | Building |
| `PersonChecked` | identity.events | Identity | Rides | Building |
| `ServiceLicenceChanged` | identity.events | Identity | Rides; Payments later | Building |
| `TripAccepted` | rides.events | Rides | Identity, Tracking, Talk, Accounts | Building |
| `TripRiderLeft` | rides.events | Rides | Identity, Tracking, Talk, Accounts | Building |
| `TripRouteChanged` | rides.events | Rides | Tracking, Talk | Building |
| `TripFilmed` | rides.events | Rides | Talk | Building |
| `TripCancelled` | rides.events | Rides | Identity, Payments, Tracking, Talk, Accounts; Support later | Building |
| `RiderApproachChanged` | tracking.events | Tracking | Rides, Talk | Building |
| `TripLooksUnusual` | tracking.events | Tracking | Support, Talk; Rides later | Building |
| `ArrivalChanged` | tracking.events | Tracking | Talk | Building |
| `TicketAnswered` | support.events | Support | Talk | Building |
| `RideComplaintMade` | support.events | Support | Rides | Building |
| `OrderFinished` | orders.events | Rides | Payments | Building |
| `EarnerFined` | orders.events | Rides | Payments | Building |
| `EarnerFineRemoved` | orders.events | Rides | Payments | Building |
| `EarnerFineTaken` | payments.events | Payments | Rides | Building |
| `TripStarted` | rides.events | Rides | Tracking, Support, Talk | Building |
| `TripFinished` | rides.events | Rides | Identity, Tracking, Support, Talk, Accounts | Building |

`RiderProfileChanged` and `PersonChecked` say whether the person is a woman, when the team knows it from the National ID. It serves only the choices between women. No service shows it to anyone, and each service that keeps it deletes it when the account is closed.

## Planned

| Message | Sent by | Read by | Step |
| --- | --- | --- | --- |
| `HolesFound` | Vision | Evidence | 4 |
| `HelmetPhotoReceived` | Identity | Vision | Later, once a model of our own is good enough |
| `HelmetChecked` | Vision | Identity | Later, once a model of our own is good enough |
| `PickupPictureReady` | Evidence | Rides | 6 |
| `TrackerSignalReceived` | The signal receiver, on `tracker.signals` | Tracking | 6 |
| `BikeNoticeAsked` | Tracking | Talk | 6 |
| `ChargeWanted`, `ChargeWithdrawn` | Rides, on `orders.events` | Payments | 7 |
| `OrderCleared`, `OrderRefused` | Rides, on `orders.events` | Payments | 7 |
| `RewardGiven` | Rides, on `orders.events` | Payments | 7 |
| `CampaignChanged` | Rides | Talk | 7 |
| `ChargeSettled`, `ChargeRefused` | Payments | Rides, Talk | 7 |
| `RefundFinished` | Payments | Rides, Talk, Support | 7 |
| `CompanyAccountChanged` | Payments | Rides | 7 |
| `CompanyMoneyLow` | Payments | Rides, Talk | 7 |
| `FeeDebtChanged` | Payments | Rides | 7 |
| `PayoutPlaceAdded` | Payments | Talk | 7 |
| `PayoutFinished` | Payments | Rides, Talk | 7 |

Every message about money carries the number of its trip, pass or payout, so the reader can refuse a second one. Amounts are frozen by Rides in the first message, and never calculated again by the reader.

Places of phones never go through Kafka. They change every few seconds and are old at once, so Tracking keeps them in Redis. The only exception is `tracker.signals`, which holds the places of bikes under a device number, is read by Tracking alone and is deleted after a short time ([Bike tracker](bike-tracker.md)).
