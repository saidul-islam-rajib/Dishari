# More features

The owner approved these on 30 December 2026. Everything here is **planned**, and nothing is built. Two are designed but switched off until the law is checked: reporting by voice (REQ-496) and sound recording (REQ-499). Every number, area and text is a setting.

## Where each one belongs

| Feature | Belongs to | Step | How it fits |
| --- | --- | --- | --- |
| Routes and times for motorbikes (REQ-495) | Phone, Live | 6 | The map adapter asks for a two-wheeler route. If the map company has none here, the app says that the route is made for cars. Narrow bridge, ending shoulder and raised crossing are new kinds in the danger list, with their own warnings |
| Rain on the way (REQ-506) | Live | 6 | Live asks a weather company for small areas and keeps the answer for some minutes, so the company never learns who rides where. It is said once, before the ride. Without data the app says nothing, and it never says that the road is safe |
| Fuel, parking and repair (REQ-511) | Live | 6 | A list that the team checks, saved on the phone with the hole map. No search while the bike moves |
| Report by voice (REQ-496) | Phone, Evidence | Off, law | The phone itself understands the words and keeps no sound. The place is where the rider began to speak. The report goes to the normal review. While it is off, the app never asks for the microphone for this |
| Shake for help (REQ-498) | Phone, Support | 5 | See [Asking for help](#asking-for-help) |
| Secret signal (REQ-514) | Phone, Support | 5 | See [Asking for help](#asking-for-help) |
| Medical card (REQ-501) | Phone only | 5 | Encrypted, left out of phone backups, and never sent. It shows after a suspected crash, without internet |
| Sound recording (REQ-499) | Phone, Support | Off, law | See [Sound recording](#sound-recording) |
| Riding style (REQ-502) | Phone only | 6 | Hard braking, sharp moves and speed are worked out on the phone and stay there. No service has a field for them, so they can't touch money or work |
| Bike service reminder (REQ-520) | Phone only | 6 | Counts kilometres since the last service. It speaks once, after the bike has stopped. A new phone asks for the last service again |
| Friends who ride together (REQ-505) | Tracking | 8 | See [Riding with friends](#riding-with-friends) |
| Notice for a risky area (REQ-503) | Rides | 6 | The offer carries the reason. Refusing it is not counted anywhere. The notice ends on its date |
| Pickup pictures (REQ-507) | Evidence, Rides | 6 | The team's pictures take the same way as all others, so faces and plates are hidden. Then Rides shows them at the pickup place. A new picture replaces the old one |
| Identity check for some cash trips (REQ-515) | Rides, Identity | 6 | See [Before a cash trip](#before-a-cash-trip) |
| Keep looking (REQ-516) | Rides | 6 | The trip stays in "Searching" until the set time and offers go out again to riders who have come online. One tap stops it. Nobody pays for a search |
| Place in the airport line (REQ-518) | Rides | 6 | A finished trip below the set length gives one return near the front, valid for a set time. The return is tied to the trip, so it can't be used twice |
| Fixed airport price (REQ-517) | Rides | 6 | See [Prices](#prices) |
| Top price on a regular route (REQ-510) | Rides, Payments | 7 | See [Prices](#prices) |
| School rides (REQ-519) | Rides, Identity, Payments, Talk | 7 | See [School rides](#school-rides) |
| Helper (REQ-512) | Support | 7 | See [The helper](#the-helper) |
| Driver for your own car (REQ-513) | Rides, Identity | Later | A trip kind without the driver's vehicle. The checks, price and receipt stay the same |

## Asking for help

Both use the same alert, contacts and steps as the [emergency button](safety-flows.md#emergency). Neither calls 999 by itself.

```mermaid
flowchart TB
    Shake["Shaking the phone"] --> Bike{"On a moving bike?"}
    Bike -- yes --> Nothing["Nothing happens"]
    Bike -- no --> Count["Siren and countdown<br/>one tap stops it"]
    Count -- not stopped --> Loud["Loud alert"]
    Secret["Hidden action chosen by the person"] --> Quiet["Secret alert<br/>screen stays the same"]
    Loud --> Both["Contacts and team are told"]
    Quiet --> Duty{"Somebody on duty?"}
    Duty -- yes --> Team["Team sees place and trip,<br/>and never rings the phone first"]
    Duty -- no --> Contacts["Contacts are told,<br/>and asked not to ring"]
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Shake,Bike,Nothing,Count,Loud,Secret,Quiet,Both,Duty,Team,Contacts planned
```

- An alert keeps its source: button, crash, shake or secret. The dashboard shows a secret one with "Don't ring" in large letters.
- The app can't say during a secret alert that nobody is on duty, because the other person may see it. So it says this when the person sets it up, and the contacts are the second way.
- Without internet, a secret alert waits and is sent when the connection is back. It never opens the SMS screen, because that would show it.

## Sound recording

**Switched off.** Nothing is built before a lawyer has checked the law. This is the design to check.

```mermaid
sequenceDiagram
    actor A as Passenger
    participant D as Rider phone
    participant S as Support
    actor St as Trained staff
    D-->>A: Both are told before it starts
    D->>D: Record, locked with a key for this trip
    Note over D: Pauses during calls, which are never recorded
    alt Somebody reports the trip
        D->>S: Locked sound for this report only
        St->>S: Opens it with a reason, which is recorded
        S->>S: Delete after the set days
    else No report
        D->>D: Delete after the set days
    end
```

The lawyer's questions: must both agree or only know, what happens when one says no, how many days, and who may ask for it.

## Riding with friends

```mermaid
sequenceDiagram
    actor L as First rider
    participant T as Tracking
    actor F as Friend
    L->>T: Start a group
    T-->>L: Invitation that works for a short time
    L-->>F: Sends it
    F->>T: I agree to be seen by this group
    loop While both ride
        F->>T: Place, for this group
        T-->>L: Friend's name and place
    end
    opt Stopped for long
        T-->>L: Voice message that this friend has stopped
    end
    F->>T: Ride ended, or left the group
    T->>T: Forget the places and the group
```

It is apart from [people nearby](ride-flows.md#other-dishari-users-nearby), who never have a name. Being hidden there doesn't change the group, and the other way round. Places are kept only in Redis, and no path is saved.

## Before a cash trip

```mermaid
flowchart LR
    Book["Books with cash"] --> Rule{"One of the admin's cases?"}
    Rule -- no --> Search["Search for a rider"]
    Rule -- yes --> Known{"Identity already checked?"}
    Known -- yes --> Search
    Known -- no --> Say["App gives the reason<br/>and two ways"]
    Say --> Check["Check the identity once"]
    Say --> Pay["Pay digitally"]
    Check --> Search
    Pay --> Search
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Book,Rule,Search,Known,Say,Check,Pay planned
```

Rides learns only "checked" from Identity, never the paper. A case can't be built on gender, religion or a home address.

## Prices

One trip can meet several price rules. Rides uses them in this order, and freezes the result in the quote.

```mermaid
flowchart LR
    Normal["Normal price"] --> Air{"Fixed airport price<br/>for this area?"}
    Air -- "yes, and chosen" --> Trip["Trip price"]
    Air -- no --> Trip
    Trip --> Top{"Top price for this<br/>route and hour?"}
    Top -- yes --> Cap["Customer pays at most<br/>the top price"]
    Top -- no --> Disc
    Cap --> Disc["Event discount or free ride"]
    Disc --> Cust["Customer pays"]
    Trip --> Rider["Rider earns from this,<br/>less the fee"]
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Normal,Air,Trip,Top,Cap,Disc,Cust,Rider planned
```

| Topic | Rule |
| --- | --- |
| Airport price | The rider sees it in the offer, and earns from it. It isn't a discount, so the company adds nothing |
| Top price | The company pays the difference to the trip price, as with a [discount](money.md#who-pays-what-for-one-trip) |
| Monthly fee | Bought like a [ride package](money.md#buying-a-ride-package): one purchase number, one charge, active only after the money has arrived |
| Limit for the company | Admins set the trips in a month and the largest difference for one trip |
| Paid once | The difference is booked under the trip's number, so a repeated message adds nothing |

## School rides

```mermaid
sequenceDiagram
    actor G as Guardian
    participant R as Rides
    participant P as Payments
    actor D as Approved rider
    participant N as Talk
    G->>R: Child, school, days and hours
    R->>R: Guardian's consent saved?
    G->>P: Pay the package once
    P-->>R: ChargeSettled
    R->>R: Plan each ride ahead
    R->>D: Offer, only to riders approved for children
    D->>R: Child is in, with the trip code
    R-->>N: TripStarted
    N-->>G: Your child got in
    D->>R: Child is out, at the school
    R-->>N: TripFinished
    N-->>G: Your child got out
```

- Without the consent, the package can't be paid. If the consent is taken back, the planned rides stop, and the unused ones are paid back.
- Cars only at first. "Approved for children" is a separate mark that a person gives in Identity, and it can be taken away at once.
- When no approved rider is found in time, the guardian is told early enough to find another way, and the ride isn't used up.
- The rider earns from the normal price. The child's name and school are encrypted, and the rider sees them only for that ride.

## The helper

```mermaid
flowchart LR
    Ask["Question, by voice or text"] --> Danger{"Sounds like an emergency?"}
    Danger -- yes --> Nine["999 first"]
    Danger -- no --> Move{"Bike moving?"}
    Move -- yes --> Wait["Waits until it stops"]
    Move -- no --> Find["Search our help pages"]
    Wait --> Find
    Find --> Sure{"Sure?"}
    Sure -- yes --> Answer["Answer with a link to the page"]
    Sure -- no --> Person["Ticket for a person"]
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Ask,Danger,Nine,Move,Wait,Find,Sure,Answer,Person planned
```

It answers only from our own pages. For the rider's own earnings it opens their earnings page, and sends no numbers anywhere. The tool that finds the answer sits behind an adapter and can be replaced. The twenty test questions run again after each change of a page.
