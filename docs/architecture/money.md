# Money flows

Everything on this page belongs to step 7 and is being built ([tasks](../payments.md)), and is first tested with pretend money (REQ-343). Prices and percentages here are examples. The real ones are settings.

## Who holds what

```mermaid
flowchart LR
    Pass["Passenger"] -->|cash| Rider["Rider"]
    Pass -->|bKash, card| Pc["Payment company"]
    Rider -->|ride package, fee owed| Pc
    Pc -->|daily settlement| Bank["Company account<br/>one bank account"]
    Bank -->|payouts, refunds| Pc
    Pc --> Way["Rider's bKash, Nagad or bank"]
    Book[("Money book<br/>in Payments")] -. checks every movement .- Pc
    Book -. checks every movement .- Bank

    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Pass,Rider,Pc,Bank,Way,Book planned
```

| Service | Decides | Never does |
| --- | --- | --- |
| Rides | The price, the discount, the fee, who has a package, whether a campaign has budget left | Books or moves money |
| Payments | What was paid, what is owed, what goes out, and when | Calculates a price |
| Identity | Whether the rider and the National ID are checked | Sees any amount |
| Payment company | Holds card numbers and moves the money | Decides what we owe |

The real money is in the **company account** (REQ-490). The money book is our proof of whose money it is. Customers and riders may stay with cash only (REQ-491).

## Who pays what for one trip

The rider earns from the **normal price**. A discount is paid by the company and never by the rider (REQ-485, 488).

| Example with a normal price of Tk 200 | Passenger pays | Company pays the rider | Our fee | Rider keeps |
| --- | --- | --- | --- | --- |
| Rider with a ride package | 200 | 0 | 0 | 200 |
| Rider who pays a cut of 10% | 200 | 0 | 20 | 180 |
| Event discount of 20%, with a package | 160 | 40 | 0 | 200 |
| Free ride, with a package | 0 | 200 | 0 | 200 |
| Free ride with a limit of Tk 150 | 50 | 150 | 0 | 200 |

A tip goes to the rider in full, on its own line. All parts are frozen in the trip when it is booked.

A fine from an earlier cancel is its own line beside these. Who pays and who gets it is in [Changing and cancelling a trip](cancelling.md#the-money).

## Buying a ride package

A package counts days, hours or kilometres with a passenger (REQ-482 to 484). Riders who are free or pay a cut need none (REQ-450).

```mermaid
sequenceDiagram
    actor D as Rider
    participant R as Rides
    participant P as Payments
    participant C as Payment company
    D->>R: Buy this package, with a number made by the phone
    R->>R: Keep the pass as "waiting", with price and size frozen
    R->>P: Open a charge for this pass
    D->>P: Pay for this order, with bKash, Nagad, bank or card
    P->>C: Start the payment with the charge number
    C-->>D: Payment page of bKash, Nagad, bank or card
    D->>C: Pays
    C->>P: Notice, perhaps twice or late
    P->>C: Is this charge really paid, and how much?
    C-->>P: Yes, with its own number
    P->>P: Charge "paid", booking and message saved together
    P->>R: ChargeSettled through Kafka
    R->>R: Start the pass once, send the receipt
```

- The notice alone is never trusted. Payments always asks the company itself.
- If the notice never comes, Payments asks again by itself. If the answer is "refused", nothing starts.
- If a rider paid twice for one pass, the second payment is sent back by itself.
- A bank transfer made by hand waits until its reference is found in the bank list. One reference is used once.
- A pass that ends during a trip doesn't stop the trip. A trip takes its kilometres once, when it finishes.

## Event discounts and free rides

One tool makes both. A campaign has a city, vehicle kinds, dates, daily hours, a value, limits and a budget (REQ-328, 485, 486). A free campaign lasts at most 30 days.

```mermaid
flowchart TB
    Ask["Passenger asks for a price"] --> On{"Campaign on for this city,<br/>vehicle, day and hour?"}
    On -- no --> Normal["Normal price"]
    On -- yes --> Free{"Is it a free ride?"}
    Free -- yes --> Nid{"National ID checked?"}
    Nid -- no --> How["Normal price, and how to get the ID checked"]
    Nid -- yes --> Limit
    Free -- no --> Limit{"Person's limit and budget left?"}
    Limit -- no --> Normal
    Limit -- yes --> Show["Show what is free or cheaper<br/>and what is still to pay"]
    Show --> Book["Booked: the company's part is reserved<br/>in the same step"]
    Book --> End{"How does it end?"}
    End -- finished --> Used["Reserved part becomes used"]
    End -- cancelled --> Back["Reserved part goes back to the budget"]

    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Ask,On,Normal,Free,Nid,How,Limit,Show,Book,End,Used,Back planned
```

- Reserving at booking means that many people booking at once can't spend more than the budget.
- The moment of booking decides. A trip booked in time stays free, even if it ends later.
- A campaign can't start without a working company account, and it stops by itself at its end or when the budget is used.
- One National ID works for one passenger account. Identity compares a protected form of the number, and tells Rides only "checked" (REQ-487).

## Points and a free day

A customer gets 2 points for every Tk 100 spent on rides, and 5,000 points give 24 hours of free rides (REQ-257, 492). Both numbers are settings.

```mermaid
flowchart LR
    Paid["Trip paid"] --> Add["Points added once for the trip"]
    Refund["Refund finished"] --> Take["The same points taken back"]
    Add & Take --> Book[("Points book in Rides")]
    Book --> Enough{"Enough points?"}
    Enough -- yes --> Start["Customer starts the free day,<br/>points taken in the same step"]
    Start --> Free["Free trips for 24 hours,<br/>the company pays the rider"]

    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Paid,Add,Refund,Take,Book,Enough,Start,Free planned
```

- Points are not money. They have their own book, where entries are only added, and the total is their sum.
- A free day works like a free campaign for one person, so the budget, the payout and the checks above are the same.
- Suggested: points come only from money really paid, free trips give none, and admins limit the price of one trip and of the day.

**Riders** have separate points: 1 point for every 50 km, and 100,000 points give Tk 10,000 or more (REQ-493). Each number is a setting.

- Suggested: only kilometres with a passenger count. They come from the finished trip, so a trip counts once.
- Kilometres below a full point are kept, so no distance is lost.
- When points are exchanged, Rides takes them once and sends `RewardGiven`. Payments books the money as owed to the rider, and it goes out with the next payout.
- Speed and riding hours never give points (REQ-282).

## Paying the rider

```mermaid
sequenceDiagram
    participant R as Rides
    participant P as Payments
    actor T as Team
    participant C as Payment company
    actor D as Rider
    R->>P: OrderFinished with the frozen parts
    P->>P: Book the company's part as owed to the rider
    alt Trip looks unusual
        P-->>D: Being checked, with the reason
        R->>T: Show the trip and its path
        T->>R: Real or not
        R->>P: OrderCleared or OrderRefused
    end
    Note over P: Every day, or when the rider asks
    P->>P: Collect what is ready, take off fees owed from cash trips
    P->>P: Keep the payout and its lines
    P->>C: Send, with the payout number
    alt Answer
        C-->>P: Sent or refused
    else No answer
        P->>C: Ask about the same number, never send a new one
    end
    P-->>D: Waiting, paid or being checked, for each trip
```

A refused payout gives its money and trips back, and they go out with the next one, once the rider has added another number. A large payout needs a second person (REQ-339).

These count as unusual (REQ-489): no real movement, one phone or one person on both sides, or the same two people too often. A person decides before anybody loses money (REQ-340).

## States of a charge and a payout

```mermaid
stateDiagram-v2
    state "Charge, money in" as In {
        [*] --> Open
        Open --> WaitingIn: person sent to pay
        WaitingIn --> Paid: company says yes
        WaitingIn --> RefusedIn: company says no
        Open --> Expired: nobody paid
        Paid --> PaidBack: refund finished
    }
    state "Payout, money out" as Out {
        [*] --> Ready
        Ready --> Approval: over the limit
        Approval --> Sending: second person says yes
        Ready --> Sending
        Sending --> Sent: company says yes
        Sending --> RefusedOut: company says no
    }
```

## Recorded only once

| What could happen twice | What stops it |
| --- | --- |
| The phone sends "buy" or "book" again | The phone's own number is unique. The first answer is given again |
| The company sends its notice again | The company's number is unique among charges, and a paid charge can't be paid again |
| Kafka delivers a message again | The inbox knows it, and a booking is unique for its subject and kind |
| A trip takes kilometres or budget twice | One use for each trip and pass, and one for each trip and campaign |
| A trip gives points twice, or a free day is started twice | One points entry for each trip and kind, and one free day for each number made by the phone |
| A fine is taken twice, or lies on two rides | One booking for each fine, and one living ride for each fine |
| Two payout runs start together | One living payout for each person, held by the database, and its money leaves "owed to the person" in the same step |
| No answer from the company | The state stays "waiting", and the same number is asked again |
| Two team members approve together | The version of the row decides, and the second is told |

These rules are unique keys in the database, not only checks in the code, so they hold with several copies of a service.

## The company account

```mermaid
flowchart LR
    Ask["Admin adds or changes the account"] --> Second["A second admin approves"]
    Second --> Test["Small test payment"]
    Test --> On["Account in use"]
    On --> Open["Packages, campaigns and payouts may start"]
    On --> Low{"Enough for the coming payouts?"}
    Low -- no --> Warn["Early warning to the admins,<br/>new campaigns wait"]

    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Ask,Second,Test,On,Open,Low,Warn planned
```

- Only roles with the right see or change it. The full account number is encrypted, and pages show the last digits.
- Without it, cash trips still work. Packages, campaigns and payouts stay closed.

## The daily check

Three lists must agree (REQ-329): the money book, the list of the payment company, and the bank's own list. Money that has left one side and not reached the other sits in "on the way". What is there for more than a set number of days goes to the team, with the trip or pass it belongs to.
