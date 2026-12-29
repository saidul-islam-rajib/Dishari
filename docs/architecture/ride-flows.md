# Ride flows

Everything on this page is **planned** for steps 6 to 8. Rides stay switched off until the government approval is saved (REQ-209), and are first tested with pretend people and money (REQ-343).

## Becoming a rider

```mermaid
stateDiagram-v2
    [*] --> Started: terms accepted
    Started --> Checking: papers, photo and vehicle sent
    Checking --> NeedsFix: something is missing or unclear
    NeedsFix --> Checking: sent again
    Checking --> Lesson: a person approves the papers
    Lesson --> Ready: safety lesson passed
    Ready --> Paused: a paper expired or a step against misuse
    Paused --> Ready: solved
    Checking --> Refused: with a reason
    Refused --> Checking: asks for a second look
```

Only Drivers stores the papers, in its own locked storage with its own key. Rides learns only "may ride", the vehicle kind and the end date (REQ-210, 277, 278, 346).

## Booking and matching

```mermaid
sequenceDiagram
    actor P as Passenger
    participant R as Rides
    participant M as Map company
    participant T as Tracking
    actor D as Rider
    participant K as Kafka
    P->>R: Pickup and destination
    R->>R: Is the service on here and now?
    R->>M: Distance, time and known serious holes on the way
    R-->>P: One price with every part, valid some minutes
    P->>R: Book with a number made by the phone
    R->>T: Riders nearby who are free and standing still
    loop Until accepted or the search time ends
        R->>D: Offer with pickup area, destination area and pay
        D-->>R: Accept, refuse or no answer
    end
    alt Accepted
        R->>R: Give the trip to exactly one rider
        R->>K: TripAccepted
        R-->>P: Name, photo, plate, arrival time and trip code
    else Nobody found
        R-->>P: Tell the passenger, no charge
    end
```

- **Order of offers:** arrival time first, then how long the rider has waited. People who chose "never again" are left out, and a wish for a woman rider is respected (REQ-259, 272, 371).
- **Two riders at once:** the trip row is locked by its version, so the second accept gets "already taken".
- **Moving riders:** an offer waits until the bike stands still (REQ-260).

## States of a trip

```mermaid
stateDiagram-v2
    [*] --> Searching
    [*] --> Planned: booked for later
    Planned --> Searching: shortly before the time
    Searching --> Accepted
    Searching --> NotFound
    Accepted --> Searching: rider changed, same price
    Accepted --> Arrived
    Arrived --> Running: right trip code
    Arrived --> Cancelled: passenger missing
    Accepted --> Cancelled
    Searching --> Cancelled
    Running --> Finished: at the destination
    Running --> EndedEarly: with a code or a problem
    Finished --> Closed: paid
    EndedEarly --> Closed: fair part paid
    Cancelled --> [*]
    NotFound --> [*]
    Closed --> [*]
```

Only the person who caused a cancellation can be charged (REQ-214). A closed trip never opens again (REQ-344). The phone and the server both keep the state and compare it after a lost connection (REQ-266).

## During a trip

```mermaid
flowchart LR
    Rider["Rider phone"] -->|place every few seconds| T["Tracking"]
    T -->|live connection| Pass["Passenger phone"]
    T -->|link that ends with the trip| Friend["Family or friend"]
    T -->|unusual stop or route| S["Support"]
    S -->|Are you okay?| Pass
    Map["Saved hole map"] -->|warnings from start to end| Rider
    Pass <-->|chat and hidden numbers| N["Talk"]
    N <--> Rider
    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    classDef building fill:#fff3c4,stroke:#9a6700,color:#3b2300
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Rider,Map built
    class T,Pass,Friend,S,N planned
```

A rider's messages are read aloud or wait until the bike stops (REQ-368).

## Price, payment and the money book

```mermaid
flowchart TB
    Base["Base, distance and time<br/>official fare for CNG"] --> Busy["Busy time, up to the admin's limit"]
    Busy --> Extra["Tolls and parking, own lines"]
    Extra --> Disc["Discount"]
    Disc --> Total["What the passenger pays"]
    Total --> Fee["Our fee: a cut, a fixed fee, nothing,<br/>a discount or free for chosen riders"]
    Fee --> Earn["What the rider earns, with the tip"]
    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    classDef building fill:#fff3c4,stroke:#9a6700,color:#3b2300
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Base,Busy,Extra,Disc,Total,Fee,Earn planned
```

The price and the fee rule are frozen in the trip when it is booked. A later change of a setting never touches it (REQ-450).

```mermaid
sequenceDiagram
    participant R as Rides
    participant K as Kafka
    participant P as Payments
    participant C as Payment company
    actor B as Passenger and rider
    R->>K: TripFinished with the frozen price
    K->>P: Read once
    alt Cash
        B->>P: Both confirm the cash
        P->>P: Rider owes our fee
    else bKash or card
        P->>C: Charge with our own number
        alt Answer
            C-->>P: Paid or refused
        else No answer
            P-->>B: Waiting, never failed
            P->>C: Ask again until it is clear
        end
    end
    P->>P: Book both sides in the money book
    P->>K: PaymentSettled
    K->>R: Close the trip and make the receipt
```

- Each booking has two sides that add up to zero, and entries are never changed.
- Every night the book is compared with the payment company, trips and payouts. Differences go to the team (REQ-329).
- Large refunds need two people, and nobody approves their own (REQ-339).
- Payouts go out on set days or on request, less the fee owed from cash trips (REQ-285, 286).
- Card numbers never reach our servers. The payment company keeps them.

## Complaint and refund

```mermaid
flowchart TB
    Trip["Something is wrong, on the trip"] --> Kind{"Danger or violence?"}
    Kind -- yes --> First["Trained staff at once<br/>both people kept apart"]
    Kind -- no --> Queue["Ticket with a named person and a time limit"]
    First --> Decide
    Queue --> Decide["Decision by the refund table, with a reason"]
    Decide --> Money{"Money back?"}
    Money -- yes --> Size{"Over the limit?"}
    Size -- yes --> Second["A second person approves"]
    Size -- no --> Back["Goes back the way it was paid"]
    Second --> Back
    Money -- no --> Answer["Answer to the person"]
    Back --> Answer
    Answer --> Again["May ask for a second decision by someone else"]
    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    classDef building fill:#fff3c4,stroke:#9a6700,color:#3b2300
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Trip,Kind,First,Queue,Decide,Money,Size,Second,Back,Answer,Again planned
```

## Chat and ratings

- A chat opens when a rider accepts, and stays open until one person stops it (REQ-364, 419, 420).
- Both people keep the full history. Staff open a chat only for a complaint or a safety case, and each opening is recorded (REQ-365, 367).
- Calls hide both numbers. Only time and length are kept.
- Both sides rate after the trip. A low rating alone blocks nobody (REQ-217).

## Live vehicles

Step 8. It needs people who use the app in those vehicles (REQ-114 to 117, 421).

```mermaid
sequenceDiagram
    participant V as Phone in a bus or on a bike
    participant T as Tracking
    participant R as Rider phone
    V->>T: Place, speed and direction with a changing random number
    T->>T: Check the vehicle kind, count many phones in one bus once
    R->>T: Follow the small areas around me
    T-->>R: Vehicles that come nearer
    R->>R: Real danger? Then "Bike from behind"
    T->>T: Delete places after minutes
```

The app never says that the road is clear.
