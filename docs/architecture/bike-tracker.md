# Bike tracker

The owner approved this on 30 December 2026 (REQ-521 to 528). Everything here is **planned**, and nothing was tried with a real tracker. The saved [Parking place](ride-flows.md#places) still works without any device (REQ-252).

A small tracker on the bike has its own SIM. It sends its place to our server, and the bike's owner sees it in the same app as everything else.

## How a signal reaches the phone

```mermaid
flowchart LR
    Bike["Tracker on the bike"] -->|"mobile internet,<br/>the maker's own format"| Rec["Signal receiver<br/>Traccar, open source"]
    Rec -->|"tracker.signals"| K[["Kafka"]]
    K --> T["Tracking<br/>checks, saves, decides"]
    T -->|"add or remove a tracker"| Rec
    T -->|live connection| App["Phone of the bike's owner"]
    T -->|"BikeNoticeAsked"| N["Talk"]
    N -->|notification| App
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Bike,Rec,K,T,App,N planned
```

| Part | Rule |
| --- | --- |
| Receiver | Only turns the maker's format into one common signal. It knows device numbers, and no person. Its own pages can't be reached from the internet |
| Replacing it | Tracking talks to our own interface, so another receiver changes only this part (REQ-523). Tests use a pretend tracker |
| `tracker.signals` | Its own topic. Only the receiver writes and only Tracking reads. Messages are deleted after a short time. It is the one topic that carries places |
| Entry from the internet | Trackers don't use HTTPS, so they can't come through the gateway. The receiver has its own open port, a limit for each device, and no way into other services except this topic |
| Server | Must always be on and reachable from the internet. A computer at home that sleeps loses signals |

## Adding a tracker

```mermaid
sequenceDiagram
    actor O as Owner of the bike
    participant App as Phone app
    participant T as Tracking
    participant D as Tracker
    O->>App: Scan or type the device number
    App->>T: Add this tracker
    T->>T: Model supported, and not on another account?
    T-->>App: Ready SMS texts for this model
    O->>D: SMS: new password
    O->>D: SMS with the new password: our server's address
    D->>T: First signal, through the receiver
    T-->>App: Switch the bike on and off now
    O->>D: Does it, standing beside the bike
    D->>T: Signals show it, near the phone's place
    T-->>App: Added
```

- The account is saved only at the end. A number that somebody only typed never shows a place.
- The database allows one living owner for each device number, so two people can't add the same one.
- Selling the bike: the owner removes the tracker. Its places are deleted, and the next owner starts from the beginning.
- The SMS texts, the supported models and what each can report are data that admins change.
- **Open until the first real device:** our server can't read the tracker's password. It knows only that the setup went through the step with the new one. Whether the chosen model reports the key and its power must be tried too.

## Live, or last seen

| The app shows | When |
| --- | --- |
| "Live", with the seconds since the signal | The newest signal is younger than the set limit |
| "Parked here, checked 20 minutes ago" | The tracker rests, and its regular sign of life has come |
| "Last seen", with the time and a grey sign | No sign of life for longer than the set limit |
| "Place not exact" | Poor GPS, or a jump that no bike can make |

A walking route opens in the map app. Signals can arrive late and in the wrong order, so the tracker's own time decides which one is newest.

## Parked, moved, stolen

```mermaid
stateDiagram-v2
    [*] --> Riding
    Riding --> Parked: owner turns on "Parked"
    Parked --> Riding: owner turns it off
    Parked --> Moved: any movement
    Moved --> Parked: "It was me", still parked
    Moved --> Riding: "It was me", riding
    Riding --> Stolen: owner marks it
    Parked --> Stolen: owner marks it
    Moved --> Stolen: owner marks it
    Stolen --> Riding: found, case closed
```

| Topic | Rule |
| --- | --- |
| Moved (REQ-524) | See [The moment the bike moves](#the-moment-the-bike-moves) |
| Power and silence (REQ-525) | Power cut, battery low, or silent for longer than the resting time allows. Each gives one notice, and one more when it is well again |
| Resting | The tracker sends rarely while parked, to spare the bike's battery, but its motion sensor stays awake. How long a bike can stand must be measured |
| Stolen (REQ-527) | From that moment the route is kept until the case is closed. The app makes a page with the bike, places and times for the police. It says clearly: don't follow the thief, call the police |
| Engine (REQ-528) | No screen, address or message for stopping it exists. The receiver's account has no right to send commands, and a test checks that none can be sent |

## The moment the bike moves

The owner decided that even one foot of movement gives a high alert at once (REQ-524). GPS can't see one foot, because it is often wrong by several metres. So the tracker's motion sensor starts the alert, and GPS only follows the bike afterwards.

```mermaid
sequenceDiagram
    participant D as Tracker
    participant T as Tracking
    participant N as Talk
    participant App as Phone of the bike's owner
    Note over D: Resting, motion sensor awake
    D->>D: Feels movement and wakes up
    D->>T: Motion signal at once, without waiting for GPS
    T->>N: BikeNoticeAsked, high alert
    N->>App: Loud notification: "Your bike was moved or touched"
    loop While it moves
        D->>T: New places, every few seconds
        T-->>App: Bike on the map
    end
    App-->>T: "It was me", or "Stolen"
```

- One signal is enough. The app doesn't wait for a second one or for a place.
- One movement gives one alert. It sounds again only when the bike moves again after standing still, or when nobody has opened the alert after the set time.
- Movement of the place alone, without a motion signal, gives no high alert, because GPS drifts while a bike stands still.
- Somebody who only bumps the bike also starts the alert. So the app says "moved or touched", and never "stolen" until the owner decides. How sensitive the sensor is stays a setting.
- The notification uses the loudest kind that each phone allows. A sound that also breaks through silent mode on an iPhone needs Apple's permission, so it is asked for early.
- Without mobile internet at the bike, no alert can arrive. Then the notice about silence is the second protection.

**A tracker model is supported only when a real test shows all of these:**

- [ ] It wakes from rest by itself when the bike is moved one foot, also slowly.
- [ ] A night standing still, with traffic passing, gives no alert.
- [ ] It sends the motion signal at once, and the receiver passes it on.
- [ ] The time from the movement to the sound on the phone is measured.
- [ ] The bike's battery lasts for the set number of days with the sensor awake.

The first device to try is the Teltonika FMC920, which uses 4G. By its maker's documents, movement wakes it, and it sends a towing alert at once while the key is off. Nobody has bought or tried it for Dishari yet. A device that reports movement only by SMS to one phone is not enough, because the alert would never reach our server.

**Known limit:** such a sensor feels a jolt or a tilt, not a distance. A very slow push may be missed, and a passing truck may set it off. So the first two tests above decide whether one foot is really noticed.

## Who sees the place

- Only the owner of the bike. A link for somebody else has an end time and can be stopped at once (REQ-526).
- Staff need a right and a reason, and each look is recorded. The owner can see that it happened.
- Old places are deleted after the set days, except in an open case.
- Notices in Kafka and on a locked phone never hold the place. The app fetches it after sign-in.
- Somebody who knows a device number could send false signals, because such trackers have no strong protection. So a place is a help for the owner, and never proof by itself. The police page says this.

## The switch

| Setting | Who can use it |
| --- | --- |
| Off | Nobody. The app shows nothing about trackers |
| Test, the first value | Chosen accounts of our own team |
| Everybody | Can be chosen only when the tracking licence is saved in Identity, as with [rides](ride-flows.md) |

## Order of building

It comes in step 6, after Tracking and Talk exist, and doesn't hold up rides.

1. A pretend tracker, the receiver, the topic and saving places.
2. Adding a tracker, the map, and "Live, or last seen".
3. Parked, notices, sharing and the stolen case.
4. The first real tracker, with a night standing still and a week of battery use measured.
