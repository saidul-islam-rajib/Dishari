# Changing and cancelling a trip

The owner decided these rules on 30 December 2026 (REQ-536 to 543, with 214, 263, 264 and 287). Everything here is **planned**: the rules come in step 6, and the money comes in step 7. Tk 20, 3 minutes, Tk 100 and all other numbers are settings.

## After the accept

| The rider sees (REQ-536) | Example |
| --- | --- |
| Distance to the pickup | 0.8 km |
| Distance from the pickup to the destination | 6.4 km |
| What the passenger pays | Tk 120 |
| Collected for Dishari, on its own line | Tk 20 |
| What the rider earns | Tk 100 |

The numbers are the frozen ones of the booking, so they match the receipt. They change only with an agreed change of the trip. The line "Collected for Dishari" doesn't tell the rider why, because an old fine of the passenger is not the rider's business.

## Changing instead of cancelling

A change of pickup, destination or stops gives no fine (REQ-263).

```mermaid
flowchart TB
    Ask["Passenger asks for a change"] --> New["New kilometres and new price<br/>shown to both"]
    New --> P{"Passenger agrees?"}
    P -- no --> Old["Trip stays as it was"]
    P -- yes --> D{"Rider agrees?<br/>asked when the bike stands still"}
    D -- yes --> Do["Trip, price and directions<br/>change together"]
    D -- "no, or no answer" --> C{"Passenger chooses"}
    C -- keep --> Old
    C -- "another rider, before the start" --> Find["Search again,<br/>nobody is fined"]
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Ask,New,P,Old,D,Do,C,Find planned
```

After the start, a rider who can't take the change goes on to the old destination, or the trip ends early and the ridden part is paid.

## Cancelling

Both can cancel from the accept until the trip starts (REQ-537). Rides decides, and the phone only shows.

```mermaid
sequenceDiagram
    actor A as Person who cancels
    participant R as Rides
    participant T as Tracking
    participant K as Kafka
    actor B as The other person
    T->>R: RiderApproachChanged: moving, standing, wrong way, arrived
    A->>R: I want to cancel, with a reason
    R->>R: Free time over? Whose fault?
    R-->>A: Fine of Tk 20, or none, and other choices first
    A->>R: Cancel, with the number of this answer
    R->>R: Trip, fine and message saved together
    opt The passenger cancelled
        R->>K: TripCancelled
    end
    R-->>B: Told at once
    opt The rider cancelled
        R->>K: TripRiderLeft
        R->>R: Search for another rider at the same price
    end
```

- **What was shown is what counts.** The answer is kept for a short time with its amount. If the free time ends while the person reads, the shown amount stays (REQ-541).
- **Our server's clock** counts the free time, never the phone's.
- **Both cancel at the same moment:** the first one counts. The second is told that the trip is already cancelled, and gets no fine.
- **Cancel and start at the same moment:** the version of the trip decides. A started trip can only be ended early.

## Who gets the fine

```mermaid
flowchart TB
    C["Cancelled after the accept"] --> S{"Accident, emergency<br/>or feeling unsafe?"}
    S -- yes --> None["No fine.<br/>The team looks at it"]
    S -- no --> F{"Inside the free time?"}
    F -- yes --> Zero["No fine"]
    F -- no --> O{"The other person's fault?"}
    O -- yes --> Other["Fine for the other person"]
    O -- no --> L{"Much later than promised?"}
    L -- yes --> Zero
    L -- no --> Self["Fine for the person<br/>who cancelled"]
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class C,S,None,F,Zero,O,Other,L,Self planned
```

| Case (REQ-264, 540) | Checked by | Fine for |
| --- | --- | --- |
| Rider stands still for the set time, or goes away from the pickup | Places in Tracking | Rider |
| Rider says "arrived" far from the pickup | Places in Tracking | Rider |
| Passenger doesn't come | Rider really at the pickup, waiting time over, passenger warned | Passenger |
| Rider is late because of the road or weather | Rider kept moving towards the pickup | Nobody |
| Rider asks the passenger to cancel, or another vehicle, plate or person comes | Said by one person, so it can't be checked at once | Nobody yet. A person in the team decides |
| Accident, emergency, feeling unsafe | Believed at once, never questioned on the screen | Nobody |

Somebody who gives a safety reason again and again is looked at by a person, and never fined by the app. One accepted offer gives at most one fine, because only one of the two can be at fault.

## The life of a fine

```mermaid
stateDiagram-v2
    [*] --> Open: amount frozen
    Open --> OnTrip: placed on the next paid ride
    OnTrip --> Open: that ride was cancelled
    OnTrip --> Taken: that ride was finished
    Open --> Taken: taken from the rider's earnings
    Open --> Questioned: person asks for a check
    Questioned --> Open: fine was right
    Questioned --> Removed: fine was wrong
    Taken --> PaidBack: found wrong later
```

- An old fine keeps its amount when an admin changes the setting.
- Open fines together never pass the highest total. A cancel above it adds no money, but still counts for a pause.
- A fine is no part of the fare. It gets no discount, gives no points, and we take no cut from it.
- It waits when the next ride is free or part of a school package.
- While it is questioned, it is not put on a ride (REQ-287). Rides keeps the question and the team's answer beside the fine, and Support isn't needed for it.

## The money

**Passenger cancelled, and the next ride costs Tk 100:**

| Next ride | Passenger pays | Next rider keeps | First rider gets | How |
| --- | --- | --- | --- | --- |
| bKash or card | 120 | 100 | 20 | The company receives 120 and owes 100 and 20 |
| Cash | 120 in cash | 100 | 20 | The next rider holds 20 that isn't theirs. It is booked as owed to the company, like a [fee from a cash trip](money.md#paying-the-rider) |

The first rider gets the money as soon as the passenger has paid, and doesn't wait for the next rider to hand it over. The company carries that small risk. The first rider gets it only if they had really started towards the pickup. Otherwise the company keeps it.

**Rider cancelled:** Tk 20 is taken from the rider's next earnings, and the passenger gets the set share off the next ride.

| Topic | Rule |
| --- | --- |
| When the passenger gets it | On the next ride. The company pays it in advance, up to a set number for each person and month. Beyond that, it waits until the rider's fine is taken |
| Why the limit | Two people could cancel on purpose again and again to ride for free |
| Same two people again | The second time goes to the team, as with [unusual trips](money.md#paying-the-rider) |
| Rider without new earnings | The fine stays open. It never becomes a bill |
| Wrong fine, already taken | The person gets it back. Whoever received the share keeps it, and the company pays |

Rides decides that a fine exists, for whom, and how much. Payments books it once, under the number of the fine. The messages go through `orders.events`:

| What | Message from Rides |
| --- | --- |
| A passenger's fine | In the list `Fines` of `OrderFinished`, with the trip that takes it: number, amount, who gets the share, and the share |
| A rider's fine | `EarnerFined`, taken off the next payout |
| A rider's fine was wrong | `EarnerFineRemoved` |
| A rider's fine was taken | `EarnerFineTaken`, from Payments. It frees the passenger's money that waited for it |
| Money off for the passenger | The part `FineCredit` of the next trip. A wrong fine that was already taken comes back the same way, or as a refund if the team chooses it |

If a passenger doesn't pay the trip that carries the fine, the whole unpaid amount belongs to that trip. The fine never goes on another ride.

## A pause after many cancels

Rides counts cancels in a sliding time (REQ-543). Free cancels count, and cancels caused by the other person or for safety don't. First comes a warning, then a pause that ends by itself. During a pause, the person can't book or get offers. A running trip, pothole warnings, the emergency button and support go on. A person can ask for a review.

## Tests that must exist

- One second before and after the free time, and an admin who changes it in the middle.
- Both cancel together, cancel and start together, and the same cancel sent twice.
- The next ride is cancelled, free, cheaper than the fine, or paid in cash.
- Two rides booked at the same time carry the fine only once.
- A fine that is removed before, during and after the ride that carries it.
- Three riders cancel one trip: three fines, one for each, and one price for the passenger.
