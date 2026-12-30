# Security

The owner asked on 30 December 2026 that nobody can break the app with false data or steal from it (REQ-529 to 534). This page holds the rules that every part must follow. It is the goal, so not every rule is built yet. The settings of the running system are in [Running it](running.md#security).

No design and no test can prove that there is no weakness. So the system has several walls, one behind the other, and the attacks are repeated with every change.

## The walls

```mermaid
flowchart LR
    Out["Phone, browser<br/>or attacker"] --> G["1. Gateway<br/>address, size and<br/>request limits"]
    G --> S["2. Service<br/>who is it, may they,<br/>is it theirs"]
    S --> R["3. Rules<br/>can this data be true"]
    R --> D[("4. Own database<br/>own name, private<br/>parts encrypted")]
    S --> L["5. Record and alert<br/>who did what"]
```

A wall never relies on the one before it. A service checks the sign-in again, also when the request comes from the gateway.

## Who might attack, and what stops them

| Attacker | Tries to | What stops it |
| --- | --- | --- |
| Stranger | Guess codes or passwords | Limits for each number, phone, address and everybody together. Codes end soon and work once. Staff need a second step |
| Stranger | Learn who has an account | The answer is the same for a known and an unknown number |
| Signed-in person | Open another person's record by changing a number | Every query asks for the owner too. The answer is "not found", as for a record that doesn't exist |
| Signed-in person | Give themselves rights, a lower price or free rides | The server decides these alone, and ignores such fields from the phone |
| Flood of requests | Make the app slow | Limits, and warnings that work without the server |
| Sender of a harmful file | Break the program that opens it | A closed process without keys or internet. Only a newly made copy is kept |
| Thief of a phone | Use the account | Sign-in from a new phone ends the old one. Keys are kept in the phone's own safe store |
| Bad staff member | Copy people's data | Only the rights of the role, a reason for private data, a record of every look, and a stop for large copies |
| Somebody inside one service | Reach the others | [Each part closed on its own](#each-part-closed-on-its-own) |
| Maker of a library | Bring in harmful code | Fixed versions, a check with every change and every night, and few libraries (REQ-531) |

## False data

Anything from a phone is only a claim. The phone app can be changed, so a check on the phone helps the person, and never protects the server.

| Claim | Checked by the server |
| --- | --- |
| A hole | Place inside the area, a believable speed, not a copy of an old picture, trust of the sender, then a person (REQ-428) |
| A place during a trip | No impossible jump, fits the time and the road. A phone's sign for an invented place lowers the trust |
| Distance and price | Worked out by Rides from the path. The number from the phone is only compared |
| Payment | Asked again from the payment company with our own number. A message from outside alone never means "paid" |
| Trip that never happened | The [checks for unusual trips](money.md#paying-the-rider), and a person before money is lost |
| Identity papers | A person looks at them, and one National ID works for one account |
| Signal of a bike tracker | Known device, possible movement. Never used as proof ([Bike tracker](bike-tracker.md)) |
| The same request again | The number made by the phone. The second one changes nothing |

Text is kept as text, never run as a command, and shown safely in the dashboard. Unknown fields, wrong types, and values outside their limits are refused before any rule runs.

## Limits for everything

```mermaid
flowchart TB
    Q["Request"] --> A{"Too many from<br/>this address?"}
    A -- yes --> No["Refused, with the time to wait"]
    A -- no --> P{"Too many from<br/>this person or phone?"}
    P -- yes --> No
    P -- no --> C{"Costly kind?"}
    C -- no --> Ok["Goes on"]
    C -- yes --> K{"Over its own limit?"}
    K -- yes --> No
    K -- no --> All{"Over the limit<br/>for everybody?"}
    All -- yes --> Alarm["Refused, and the team is alerted"]
    All -- no --> Ok
```

- Costly kinds are those that cost money, reveal something or take long: codes, sign-ups, prices, bookings, offers, messages, uploads, searches, sharing links and downloads of own data (REQ-174).
- A new address in a service must name its kind. Without one it gets the strictest limit.
- Many phones can share one internet address, so the limit for an address is wide, and the one for a person is narrow.
- The emergency call never passes through our server. An emergency alert has its own limit and is never refused because of other requests.
- When the shared counter is down, each gateway counts in its own memory. People can still sign in, and are still limited.

## Each part closed on its own

If one part is broken into, the others stay safe (REQ-532).

```mermaid
flowchart LR
    CA["Issuer of short proofs"] -.-> G & A & B
    G["Gateway"] -->|"both sides<br/>prove who they are"| A["Service A"]
    A -->|"own name"| Da[("Database A")]
    B["Service B"] -->|"own name"| Db[("Database B")]
    A -->|"writes only<br/>its own topic"| K[["Kafka"]]
    K -->|"reads only the<br/>topics it needs"| B
```

| Rule | Meaning |
| --- | --- |
| Every program has its own proof | It is made for one service, ends soon and is renewed by itself. No two share one, and none is in the code or a picture of a container |
| Being inside the network proves nothing | Gateway, services, Kafka, database and file storage all ask who is calling |
| A direct call names the caller | Rides may ask Payments to open a charge. Evidence may not. The person's own sign-in goes along and is checked as well |
| Kafka rights follow the [message list](messages.md) | "Sent by" may write and "Read by" may read. Nothing else is allowed |
| A topic with many writers never carries a decision | Services may announce their settings and rights together. A changed setting or right comes only from a topic that Accounts alone can write |
| Networks | A program is only on the networks it needs. What opens files has no way out |
| Keys | Identity and Payments have their own keys. A key can be changed without stopping the app, and old data is then encrypted again |

A test signs in as each service and tries everything that is not in its list.

## The phone apps

| Attack (REQ-533) | Rule |
| --- | --- |
| Listening on public Wi-Fi | Only HTTPS, checked against the phone's own trusted list. A certificate that somebody adds to the phone is not accepted |
| Lost or stolen phone | Keys are in the phone's safe store. The hole map is no secret, but private data on the phone is encrypted. The owner or the team can end the sign-in from elsewhere |
| Changed copy of the app | Google's and Apple's checks tell the server whether the app is ours. This lowers trust and adds checks, but doesn't shut out an honest person with an unusual phone |
| Another app on the phone | Private pages are hidden in the list of open apps. Links into the app only open pages, and never do something by themselves |
| Reading our app's files | No key or secret of ours is inside. A map key works only for our app |

## Speed under load

| Rule | Value |
| --- | --- |
| Goal (REQ-530) | 95 of 100 answers within one second, and no failed answer |
| With every change | A short load test on a copy of the system. A clearly slower result stops the change |
| Before the launch | A long test with the expected number of users (REQ-342), a sudden rush, and one service switched off |
| Written with each result | Number of test users, the computers and the mix of requests |

When it gets too much, the app gives up things in this order: history and pictures first, then searches, then new bookings. Running trips, warnings and emergency alerts stay.

## When a change is accepted

```mermaid
flowchart LR
    C["Change"] --> T["Tests and rules"] --> W["Known weaknesses<br/>in libraries"] --> X["Attacks on a copy<br/>of the system"] --> V["Speed under load"] --> M["Into main"]
    W & X & V -- fails --> Back["Back to the builder"]
```

- Attacks run only against our own copy, never against the systems of others or real people's data.
- Every new command needs three tests: without sign-in, without the right, and with somebody else's record.
- A weakness that is found becomes a test first, and is then repaired.
- Before the launch, an outside company attacks a copy of the system with invented people. Every serious problem is repaired and tried again by them (REQ-534).
- Details of an open weakness are written privately, never in this public repository. After the repair, only the rule stays here.

## If something is stolen anyway

1. **Stop it:** end the sign-ins, change the keys, and close the one service. The others go on.
2. **Know it:** the records show who opened what and when. Nobody, also no admin, can change them.
3. **Tell people:** those affected and the authorities, as the law asks. The text is ready beforehand.
4. **Repair and learn:** a test for the attack is added before the service opens again.

A practice of these four steps belongs to the launch check in step 9.
