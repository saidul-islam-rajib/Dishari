# Messages

Services tell each other what happened through Kafka. The marks are explained in [Architecture](../architecture.md#what-the-marks-mean).

## Rules

- Each service has one topic, `{service}.events`. Building blocks used by all have their own: `settings.events` and `access.events`.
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
| `SettingValueChanged` | settings.events | Accounts | Live, Evidence | Built |
| `RightsDeclared` | access.events | Live, Evidence at start | Accounts | Built |
| `StaffRightsChanged` | access.events | Accounts | Live, Evidence | Built |
| `SessionClosed` | access.events | Accounts | Live, Evidence | Built |
| `ActionRecorded` | access.events | Live, Evidence | Accounts | Built |
| `CodeSendingAsked` | accounts.events | Accounts | Accounts | Built |
| `RecoveryNoticeAsked` | accounts.events | Accounts | Accounts | Built |
| `AgeChanged` | accounts.events | Accounts | Evidence | Built |
| `AccountDeleted` | accounts.events | Accounts | Evidence, later every service | Built |
| `ConsentChanged` | accounts.events | Accounts | Nobody yet | Built |
| `MembershipChanged` | accounts.events | Accounts | Nobody yet, planned for Drivers | Built |
| `BlockedNumberUsed` | accounts.events | Accounts | Evidence | Building |
| `FileReceived` | evidence.events | Evidence | Vision | Built |
| `HoleDecided` | evidence.events | Evidence | Live | Built |
| `RiderBlockChanged` | evidence.events | Evidence | Accounts | Building |
| `HoleVisited` | evidence.events | Evidence | Live | Building |
| `PicturesWanted` | evidence.events | Evidence | Vision | Building |
| `WarningDoubted` | evidence.events | Evidence | Live | Building |
| `FileChecked` | vision.events | Vision | Evidence | Built |
| `PicturesCut` | vision.events | Vision | Evidence | Building |
| `FileRefused` | vision.events | Vision | Evidence | Built |
| `FileLocked` | vision.events | Vision | Evidence | Built |
| `HoleStateChanged` | live.events | Live | Evidence | Built |

## Planned

| Message | Sent by | Read by | Step |
| --- | --- | --- | --- |
| `HolesFound` | Vision | Evidence | 4 |
| `EmergencyAlertRaised` | Support | Talk | 5 |
| `TicketAnswered` | Support | Talk | 5 |
| `RefundDecided` | Support | Payments | 5, 7 |
| `DriverStateChanged` | Drivers | Rides, Tracking, Talk | 6 |
| `ServiceLicenceChanged` | Drivers | Rides, Payments | 6 |
| `TripAccepted` | Rides | Tracking, Talk | 6 |
| `TripStarted` | Rides | Tracking, Talk | 6 |
| `TripFinished` | Rides | Payments, Tracking, Talk | 6 |
| `TripCancelled` | Rides | Payments, Tracking, Talk | 6 |
| `TripLooksUnusual` | Tracking | Support | 6 |
| `PaymentSettled` | Payments | Rides, Talk | 7 |
| `FeeDebtChanged` | Payments | Rides | 7 |
| `PayoutFinished` | Payments | Talk | 7 |

Places of phones never go through Kafka. They change every few seconds and are old at once, so Tracking keeps them in Redis.
