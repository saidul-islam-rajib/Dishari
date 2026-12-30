# Ride flows

Everything on this page is **planned** for steps 6 to 8. Rides stay switched off until the government approval is saved (REQ-209), and are first tested with pretend people and money (REQ-343).

## Becoming a rider

Every account is a customer. The person adds a rider profile to it, and switches between the two in the app (REQ-249).

| Step | What the person gives |
| --- | --- |
| 1 | City, and a friend's code if there is one |
| 2 | Bike, CNG or car, with brand, model and plate |
| 3 | Clear photo of the face |
| 4 | National ID and driving licence |
| 5 | Registration and tax token, and fitness and insurance papers where needed |
| 6 | The BRTA certificate of the vehicle (REQ-209) |
| 7 | The safety lesson (REQ-278) |

The steps and papers of each vehicle kind are data that admins change (REQ-277).

```mermaid
stateDiagram-v2
    [*] --> Started: rider terms accepted
    Started --> Checking: papers, photo and vehicle sent
    Checking --> NeedsFix: something is missing or unclear
    NeedsFix --> Checking: sent again
    Checking --> Lesson: a person approves the papers
    Lesson --> Ready: safety lesson passed
    Ready --> Online: has a package, is free or pays a cut
    Online --> Ready: goes offline or the package ended
    Ready --> Paused: a paper expired or a step against misuse
    Paused --> Ready: solved
    Checking --> Refused: with a reason
    Refused --> Checking: asks for a second look
```

Only Identity stores the papers, in its own locked storage with its own key. Rides learns only "may ride", the vehicle kind and the end date (REQ-210, 346). A trip that has started is always finished, also when the package ends (REQ-484).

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
    P->>R: Book with a number made by the phone, maybe for a chosen rider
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

- **A chosen rider:** the offer goes to that rider alone first. If they are busy, far away, silent or say no, the passenger is told and may take another (REQ-476).
- **Who gets offers:** only riders who are online, checked, and have a package, are free or pay a cut (REQ-484).
- **Order of offers:** arrival time first, then how long the rider has waited. People who chose "never again" are left out, and a wish for a woman rider is respected (REQ-259, 272, 371).
- **Two riders at once:** the trip row is locked by its version, so the second accept gets "already taken".
- **Moving riders:** an offer waits until the bike stands still (REQ-260).

## Meeting at the pickup

An offer shows only the area. After the accept, the rider sees the exact pickup place, and each of the two sees where the other one is (REQ-372, 535).

```mermaid
sequenceDiagram
    actor P as Passenger
    participant T as Tracking
    participant R as Rides
    actor D as Rider
    R-->>D: Accepted: exact pickup place
    R->>T: TripAccepted: these two may see each other
    loop Until the trip starts
        D->>T: Place
        T->>T: Distance left along the road
        T-->>P: Rider on the map, distance left, state and arrival time
        T-->>D: Distance left
        P->>T: Place, if allowed
        T->>T: Has the passenger moved away?
        T-->>D: Then: second place with directions
    end
    opt Moved farther than the set limit
        R-->>P: New pickup here? With the new price, if it changes
        P->>R: Yes
        R-->>D: New pickup, may refuse without a penalty
        R->>T: TripRouteChanged
    end
    P->>D: Trip code
    R->>T: TripStarted: stop showing the passenger
```

**What the rider sees**

| Passenger | On the rider's map |
| --- | --- |
| At the pickup, or walking towards it | One place: the pickup |
| Moved away by more than the small limit | Two places: "Pickup" and "Passenger is here now". The voice says so and the directions lead to the passenger, so the rider touches nothing while riding. Standing still, the rider can choose the pickup again |
| Still walking | The second place moves along. The directions change only when the passenger stands still, so they don't jump |
| Moved farther than the large limit | The pickup stays until the passenger confirms a new one and has seen the price |
| No permission, or no signal | The pickup alone, and the time of the last known place. Chat and hidden calls still work |

**What the passenger sees**

| State | Meaning |
| --- | --- |
| Coming to you | Rider on the map, with the arrival time |
| Finishing another trip | Said openly, with a longer arrival time |
| Almost there | Inside the set distance. A notification comes too |
| Arrived | The rider stands at the pickup or beside the passenger. The waiting time starts |
| Not moving, or going another way | Shown after the set time, with chat and change of rider |
| No signal | The last place with its time, never as live |

**The distance left**

From the accept until the rider arrives, both phones always show how far the rider still has to go (REQ-372, 535).

| Topic | Rule |
| --- | --- |
| One number | Tracking calculates it along the planned road, and both phones show the same one. It is never a straight line |
| How it looks | "1.4 km" from 1 km up, "350 m" below, in steps of 10 m. Near the pickup, where GPS can't tell more, "Almost there" stands beside it |
| Where to | The place the directions lead to: the pickup, or the passenger when the second place is used |
| Rider takes another road | The road is planned again and the number follows, also when it grows |
| Rider's place is old | The passenger sees "350 m, 40 seconds ago" in grey, and the number stops. The rider's own phone goes on counting by itself on the saved road |
| No road found | "About 1.4 km" in a straight line, marked as "About" |
| For the rider | Large on the screen, together with the next turn. The voice says it only at set distances, and a pothole warning always goes first |
| Finishing another trip | The rest of that trip is counted in, and the screen says so |

| Topic | Rule |
| --- | --- |
| Who sees the passenger | Only the rider who accepted. With a new rider, the old one loses it at once |
| How long | From the accept until the trip starts or is cancelled. The server stops it, even when a phone goes on sending |
| Kept | Only the newest place, for some seconds, in Redis. No path of the passenger is saved |
| Asked before | The phone's location permission, with the reason. A switch for each trip turns it off |
| GPS errors | A place with a large error never makes a second place. Several good ones are needed |
| Money | The live place never changes the price. Only a new pickup that the passenger confirmed does |
| Missing passenger | Waiting time counts at the confirmed pickup. A rider who was led to the second place doesn't lose it (REQ-214) |

Both limits, the times, the distances and the steps are settings.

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
    Arrived --> Cancelled: passenger missing, or cancels
    Arrived --> Searching: rider cancels, same price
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

Only the person who caused a cancellation can be charged (REQ-214). Free time, fines and changes of a trip are in [Changing and cancelling a trip](cancelling.md). A closed trip never opens again (REQ-344). The phone and the server both keep the state and compare it after a lost connection (REQ-266).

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

| Also decided | How it fits |
| --- | --- |
| Helmet photo before going online (REQ-497) | Identity asks every few days, only when the rider stands still. A person looks at face and helmet and decides. A refused rider can write a note and send a new photo. The photo is deleted after the decision. Vision looks first later, once a model of our own is good enough |
| The rider films the trip (REQ-500) | The passenger is told first. The video stays encrypted on the rider's phone and leaves by itself after some days. It goes to a locked place of Support only with a report, and never to the pothole videos |
| Women riders choose women customers (REQ-504) | A switch in Rides, used when offers are made. Whoever hasn't shared this detail simply isn't offered, and nobody is asked for it |
| Trip on the lock screen (REQ-508) | Talk sends the minutes left, the plate and the trip code to the phone's own live notice. Admins and the person can switch it off |
| Booking in WhatsApp (REQ-509) | Talk turns the messages into the same commands that the app sends. Rides sees no difference, so price, checks and safety are the same. The number must belong to an account |

A rider's messages are read aloud or wait until the bike stops (REQ-368).

The price, payment and payout are in [Money flows](money.md).

## What each side sees of the other

| | Customer sees of the rider | Rider sees of the customer |
| --- | --- | --- |
| Person | Photo, first name, time with us | First name, and the photo if allowed |
| Record | Rating with details, praise, trips, total kilometres | Rating, praise, trips |
| For the trip | Vehicle, plate, live place from the accept to the end | How they like to be picked up, and the live place until the trip starts |
| Chat | Their own chat, also from old trips | Their own chat with this customer |
| Phone number | Never | **Hidden.** Only if the customer switched it on, and only during the trip |
| Never | Home address, papers | Exact addresses after the trip (REQ-275) |

Identity shows the first name, photo and vehicle of a rider who may work now to every signed-in person. It shows the number plate only to the customer of the running trip, once Rides tells it which trip that is (REQ-216).

The switch for the number belongs to Accounts and is off at first (REQ-476 to 478). Accounts reads which trip is running, and shows the number to that rider alone. The number never travels through Kafka and is never copied to another service.

## Ride history and monthly numbers

```mermaid
flowchart LR
    Trip["Finished trip"] --> Rec["Receipt in Rides<br/>start, end, km, time, price parts"]
    Phone["Rider phone"] -->|four warning numbers| Rec
    Pay["Payments"] -->|paid, refunded, paid out| Rec
    Rec --> Cust["Customer<br/>spent, trips, km, time, savings"]
    Rec --> Ride["Rider<br/>price, fee, tip, bonus, earned,<br/>waiting or paid"]
    Rec --> Month["Month = sum of its receipts"]
    Month --> Cust & Ride
    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    classDef building fill:#fff3c4,stroke:#9a6700,color:#3b2300
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Trip,Rec,Phone,Pay,Cust,Ride,Month planned
```

A month is always added up from the receipts, so it can't differ from them. A refund lowers it (REQ-274, 284, 480, 481).

## Places

| Place | Where it is kept |
| --- | --- |
| Home, Office, Parking and own places (REQ-252) | Rides, encrypted, and on the phone for use offline. Only the owner sees them |
| Recent places (REQ-461) | Rides. One tap removes a place for good |
| Missing places and corrections (REQ-207, 455) | Support as a ticket. After approval everybody can find them |

Parking is one tap after a ride, and replaces the old parking place.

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

## Other Dishari users nearby

Step 8. People on an active ride see other people on an active ride around them, whether the ride is booked or not (REQ-494). The same places give the danger warnings (REQ-114 to 117, 421).

```mermaid
sequenceDiagram
    participant V as Phone on an active ride
    participant T as Tracking
    participant R as Rider phone
    V->>T: Place, direction, speed and vehicle kind<br/>under a random number that changes often
    T->>T: Count many phones in one bus once
    R->>T: I am riding too, follow the small areas around me
    T-->>R: Vehicle kind, direction and rough place, without any person
    R->>R: Show vehicle, direction and rough distance on the map
    opt Comes nearer fast, or stops suddenly ahead
        R->>R: Say "Bike from behind"
    end
    T->>T: Forget each place after some seconds
```

| Topic | Rule |
| --- | --- |
| Who is seen | Only a ride that is active. The sign goes within seconds after the ride ends |
| Who can see | Only somebody on an active ride, and only around their own place |
| Never sent | Name, photo, account, trip, exact speed or where the ride goes |
| Start and end of a ride | Hidden for the first and last few hundred metres, so nobody learns a home |
| Following somebody | The random number changes often, and also after a pause, so a sign can't be followed for a whole ride |
| Kept | Nothing about who was near whom. Trip paths are a separate record of booked trips |
| Consent | Said clearly at first use, with a switch to stop being seen. Hole warnings don't depend on it |
| While riding | Signs are silent. Only real danger speaks, and hole warnings come first |

All numbers are settings. Phones without the app are not seen, so the app never says that the road is clear.
