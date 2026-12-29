# Safety flows

The marks are explained in [Architecture](../architecture.md#what-the-marks-mean). Numbers in the pictures are defaults, and each one is a setting.

## Sign in with a code

**Built**, with WhatsApp as the first way, SMS, email and calls, in the order set by admins (REQ-454). No sender company is connected yet, so a pretend sender carries the codes. Warnings need no account. An account is needed for uploads and rides (REQ-109, 185, 248).

```mermaid
sequenceDiagram
    actor P as Person
    participant App as Phone app
    participant A as Accounts
    participant K as Kafka
    participant S as WhatsApp, SMS, email or call company
    App->>A: Register the phone with a random install ID
    A-->>App: Phone ID and its secret
    P->>App: Types the number, or an email if admins allow it
    App->>A: Ask for a code
    A->>K: CodeSendingAsked
    K->>A: Read again, so a slow company blocks nobody
    A->>S: Send 6 digits by the first way that is on, valid 5 minutes
    opt No code came
        P->>App: Choose another way, nothing is typed again
    end
    P->>App: Types the code
    App->>A: Code, and the name if asked
    alt New number
        A->>A: Open an account
    else Known number on a new phone
        A->>P: Ask for the name on the account
        A->>A: Sign the old phone out
    end
    A-->>App: Short token of 5 minutes and a long one of 90 days
    A->>K: SessionClosed for the old phone
```

Admins switch each way on or off, and set the order, length, time and tries. The last way can't be switched off. Somebody who signed up by email confirms a phone number before a ride or an upload.

Every new account is a customer. Riding for money needs a [rider profile](ride-flows.md#becoming-a-rider).

Staff sign in with a password and a second step, and stay signed in for 12 hours. A long token works once. If an old one is used again, the session ends.

## From a filmed hole to a warning

**Built** for reports with a picture or video. Staff rides are **building**. The model is **planned** for step 4.

```mermaid
sequenceDiagram
    participant S as Phone
    participant E as Evidence
    participant F as File storage
    participant V as Vision
    participant T as Reviewer
    participant L as Live
    participant R as Rider phone
    S->>E: Report with place and time
    S->>E: File in pieces of 2 MB
    E->>F: Keep in the closed first place
    E->>V: FileReceived
    V->>F: Read the first copy
    V->>V: Remove hidden data, blur faces and plates, judge the content
    alt Clean
        V->>F: Keep a new checked copy
        V->>E: FileChecked
    else Indecent
        V->>E: FileLocked, nobody can open it
    else Broken or wrong kind
        V->>E: FileRefused
    end
    T->>E: Take the next report, held for 10 minutes
    T->>E: Approve with type, size and place
    E->>L: HoleDecided
    L->>L: Add the danger with its history
    R->>L: Ask for changes every 40 seconds while online
    L-->>R: Only the changed areas
    R->>R: Warn in time, also offline
```

## States of a report

**Built.** The step by three riders works only when manual review is switched off, and is **building**.

```mermaid
stateDiagram-v2
    [*] --> Waiting
    Waiting --> Approved: a reviewer approves
    Waiting --> Rejected: a reviewer rejects
    Waiting --> Unsure: two reviewers can't tell
    Waiting --> Approved: three different riders, review off
    Approved --> Waiting: undone
    Rejected --> Waiting: undone
    Approved --> Rejected: second look
    Rejected --> Approved: second look
```

## States of a danger

**Built.** A temporary filling keeps the hole active (REQ-034).

```mermaid
stateDiagram-v2
    [*] --> Active: approved, or added by staff
    Active --> Active: moved, changed, filled, confirmed
    Active --> Repaired: repair confirmed
    Active --> Merged: joined with another
    Active --> Removed: approval taken back
    Repaired --> Active: undone or seen again
    Merged --> Active: undone
    Removed --> Active: approved again
```

## Deciding a warning on the phone

**Built**, except the longer distances and the lane, which are **building** (REQ-001, 003, 004, 479). Every ride starts with warnings on. The details are in [How the warning is decided](../hole-map.md#how-the-warning-is-decided).

```mermaid
flowchart TB
    Gps["New place, each second"] --> Sure{"GPS good enough?"}
    Sure -- no --> Tell["Tell the rider that warnings are paused"]
    Sure -- yes --> Ahead{"Danger ahead, on this road<br/>and in this direction?"}
    Ahead -- no or unsure --> Silent["Stay silent"]
    Ahead -- yes --> Lane{"Sure of the rider's lane?"}
    Lane -- "sure, other lane" --> Hold["Stay silent,<br/>until the rider is in that lane"]
    Lane -- "sure, own lane" --> Dist
    Lane -- not sure --> Dist["Distance = the longer of<br/>the admin's distance and the gentle slowing distance"]
    Dist --> Near{"Inside that distance<br/>and not warned yet?"}
    Near -- no --> Silent
    Near -- yes --> Late{"Too late for a voice?"}
    Late -- yes --> Vib["One vibration"]
    Late -- no --> Most["Most serious first,<br/>close ones joined"]
    Most --> Signal["Voice, text, vibration or beep"]
    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    classDef building fill:#fff3c4,stroke:#9a6700,color:#3b2300
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Lane,Hold building
    class Gps,Sure,Tell,Ahead,Silent,Dist,Near,Late,Vib,Most,Signal built
```

The admin's distance is 200 m at 40 km/h, 300 m at 50 km/h, and 400 m at 60 km/h or in rain, fog or at night. A hole saved without a lane counts for every lane on its side.

Phone GPS is often wrong by more than a lane is wide. So the lane hides a hole only when the phone is sure, and test rides measure how often it is right. Warning when the lane is unclear is a suggestion that waits for the owner (REQ-479), and a setting can switch it off.

## How good the warnings were

**Building** on the phone, **planned** for ride history (REQ-481).

| The app | There was a hole in the rider's lane | There was none |
| --- | --- | --- |
| Warned | Correct | Wrong |
| Stayed silent | Missed | Rightly silent |

- The phone keeps each warning, and each known place that it passed silently with the reason. The exact places stay on the phone.
- After the ride, a tap marks a warning as wrong. What nobody has checked is shown as "not checked yet", never as correct.
- For a booked trip, the phone sends only the numbers to Rides, so that both people see them. When the team later changes a hole, the phone corrects its numbers and sends them again.

## Working offline

**Built** for the hole map. Waiting reports are **building**.

```mermaid
sequenceDiagram
    participant App as Phone app
    participant M as Saved on the phone
    participant S as Server
    App->>M: Read the hole map and settings
    Note over App,M: Warnings work from here alone
    App->>M: Keep a new report with its own number
    S--xApp: No internet
    S-->>App: Internet is back
    App->>S: Which areas have a new version?
    S-->>App: Only those areas
    App->>S: Send waiting reports, then their files on Wi-Fi
    S-->>App: A report sent twice counts once
```

## Steps against misuse

**Building.** Each step has a reason, an end date and a record. Warnings go on in every state (REQ-176 to 179).

```mermaid
stateDiagram-v2
    [*] --> Good
    Good --> Warned: first misuse
    Warned --> Limited: again, fewer uploads
    Limited --> Suspended: again, for some days
    Suspended --> Blocked: again
    Good --> Blocked: very serious misuse
    Warned --> Good: time ends
    Limited --> Good: time ends
    Suspended --> Good: time ends
    Blocked --> Good: another person lifts it after a review
```

## Emergency

**Planned**, step 5. The call uses the normal phone network and never waits for our server (REQ-196 to 204).

```mermaid
flowchart TB
    Button["Rider presses the emergency button"] --> Dial["Dialler opens with 999<br/>place in words on the screen"]
    Crash["Phone notices a hard stop or fall"] --> Ask["Loud countdown<br/>I'm okay"]
    Ask -- pressed --> Mark["Offer to mark the place as dangerous"]
    Ask -- no answer --> Alert
    Dial --> Alert["Alert with place and time"]
    Alert --> Net{"Internet?"}
    Net -- yes --> Support["Support service"]
    Net -- no --> Sms["Ready SMS to emergency contacts"]
    Support --> Contacts["Contacts get place and call-back number"]
    Support --> Duty{"Somebody on duty?"}
    Duty -- yes --> Person["A named person calls the rider,<br/>and 999 when needed"]
    Duty -- no --> Say["The app says that nobody is on duty"]
    Person --> Log["Every step is recorded"]
    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    classDef building fill:#fff3c4,stroke:#9a6700,color:#3b2300
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Button,Dial,Crash,Ask,Mark,Alert,Net,Support,Sms,Contacts,Duty,Person,Say,Log planned
```

The app never calls 999 by itself. On iPhone the rider presses Send for an SMS, because Apple allows no other way. Google Play's SMS rules are checked before step 5.
