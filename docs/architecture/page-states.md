# Loading, bad network and pages that aren't available

The owner decided on 30 December 2026 that no page may stay blank or stuck (REQ-546, 547). It holds for both phones and the dashboard. The common errors from the server, the lowest app version, the shared page frame and the pause for repairs are **built**, see [what was built](../page-states.md). The number for each action beyond payments and bookings, and the status file, are **planned**.

## One frame around every page

A page never draws these states itself. It gives its data to one shared frame, and the frame decides. A test refuses a page without it.

```mermaid
stateDiagram-v2
    [*] --> Saved: old data on the phone
    [*] --> Loading: nothing saved
    Loading --> Ready: answer
    Loading --> Empty: answer without entries
    Loading --> Slow: slow time is over
    Slow --> Ready: answer
    Slow --> Failed: waiting time is over
    Loading --> Failed: error or no internet
    Failed --> Loading: Try again, or internet is back
    Saved --> Ready: newer answer
    Saved --> SavedOld: no answer
    SavedOld --> Ready: internet is back
```

| State | The person sees | First value |
| --- | --- | --- |
| Loading | Grey shapes of the page. Nothing in the first moment, so fast pages don't flicker | Shapes after 0.3 s |
| Slow | "The internet is slow", still loading, with "Try again" | After 5 s |
| Failed | What happened, in plain words, and "Try again" | After 20 s |
| Saved, old | The saved page, with "From 10:42" and a small note | At once |
| Empty | What will be here one day, and what to do first | |
| No internet | A line at the top on every page, with saved data under it | When the phone reports it or a request can't leave |

All times are settings that the phone keeps, so they work without internet.

## One list of errors

All services already answer with the same list of kinds and a code. The frame chooses the screen by the kind, and the text by the code. No page looks at numbers such as 404, and an unknown code gives the general text, never a computer error.

| Kind from the server | Screen | Main button |
| --- | --- | --- |
| `NotFound` | "This page isn't available" | Back to the list it belongs to |
| `Forbidden` | "You can't open this page" | Home. In the dashboard also "Ask for this right" |
| `Unauthenticated` | "You are signed out" | Sign in, and then back to the same page |
| `Limited` | "Too many tries", with the seconds left | Try again, active when the time is over |
| `Conflict` | "Somebody changed this meanwhile" | Show the new version. What the person wrote stays |
| `Invalid` | No own screen. The words stand at the field | |
| `Unavailable` | "This part isn't working right now". The rest of the app goes on | Try again |
| `Unavailable`, code for maintenance | "We are working on the app", with the time it should end | Try again |
| Answer 426, code to update | "Please update the app" | App shop |
| Something unexpected | "Something went wrong on our side", with a short number for support | Try again, Support |

A page that exists but isn't yours gives `NotFound`, as if it didn't exist. So nobody can find out by trying which trips or people exist. `Forbidden` is only for whole parts, such as a dashboard page without the right.

## Trying again without sending twice

```mermaid
sequenceDiagram
    actor P as Person
    participant App
    participant S as Service
    P->>App: Pay, book or send
    App->>App: Makes a number for this action and saves it with the text
    App->>S: Request with the number
    S->>S: Saves action and number together
    S--xApp: The answer gets lost
    App-->>P: "We don't know yet if it worked"
    P->>App: Try again
    App->>S: Same request, same number
    S-->>App: The first answer again
    App-->>P: Done, once
```

- Reading is repeated by the app itself, a few times, with growing and slightly different pauses. So thousands of phones don't all come back in the same second after an outage.
- Money, bookings and sending are repeated by themselves only with the same number.
- The number belongs to the action, not to the tap. It changes only when the person changes what they send.
- The button is off while a request runs. After the app is closed and opened, the unfinished action is still there.
- For money, the app never says "failed" when it doesn't know. It asks the server for the state first.

## When the main system is down

Planned maintenance is a pause that an admin switches on in the settings, with its end. The gateway then answers the phones with the maintenance code, and lets through what a rider on the road needs. But a system that is down can't say so. So there is a small **status file**, on another host with another address:

```mermaid
flowchart LR
    App["Phone or dashboard"] -->|1. asks| G["Gateway"]
    G -.->|no answer, but internet works| App
    App -->|2. reads| F["Status file<br/>other host"]
    F --> Page["Public status page<br/>REQ-351"]
    Team["Staff with the right"] -->|writes| F
    Watch["Check from outside"] -->|"no answer for some minutes"| F
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class F,Page,Team,Watch planned
```

| Topic | Rule |
| --- | --- |
| Content | Which parts work, a short text in Bangla and English, the expected end, the lowest app versions. No personal data |
| Trust | It is signed with a key that the app knows. An unsigned or older file is ignored, so nobody can lock people out with a false one |
| When it is read | Only if the gateway doesn't answer while the internet works, and not more than once in some minutes |
| File can't be read either | "We can't reach our servers", with "Try again". Never a guess |
| Time has passed | "It takes longer than planned", and not an old time |

**Too old app version** (REQ-148). The gateway already refuses versions below the lowest one, and lets chosen paths through. These are the hole map, the kinds of danger, and what an emergency needs: sending alerts, the emergency contacts and numbers, and renewing the sign-in. An old app must still be able to call for help. The app remembers the answer, so the update screen also comes at the next start without internet. It never appears during a ride (REQ-237), only after it.

## What always works

- Pothole warnings, a running trip on the phone and the emergency button don't use this frame. No state covers them.
- Every full screen above carries the emergency button, also when signed out. Without internet, it calls 999 by phone.
- During a ride no such screen opens. A small sign shows that the network is gone.
- The texts of all states are inside the app, in every language, because they are needed when nothing can be loaded.

## Tests that must exist

- Every page in the list of pages, with: slow, no answer, no internet, empty, and each kind of error. A new page is in this test by itself.
- The internet goes away while a person writes, and comes back.
- The answer to a payment gets lost three times: one charge.
- The app is closed between sending and the answer.
- A page of somebody else and a page that doesn't exist give the same answer.
- Status file: missing, unsigned, older than the last one, with an end that has passed.
- Update needed during a ride: the screen comes after it.
