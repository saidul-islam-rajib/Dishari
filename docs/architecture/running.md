# Running it

The marks are explained in [Architecture](../architecture.md#what-the-marks-mean). The commands are in [Running the server](../running-the-server.md).

## Today: one computer

**Built.** Docker Compose starts everything. Only the gateway can be reached from outside.

```mermaid
flowchart TB
    Net(["Internet"]) --> Proxy["HTTPS entry<br/>chosen with the hosting"]
    Proxy --> G["Gateway"]
    subgraph Inside["Closed network"]
        G --> Dash["Dashboard files"]
        G --> A["Accounts"] & L["Live"] & E["Evidence"] & S["Support"]
        V["Vision<br/>read-only, no rights"]
        G --> Redis[("Redis<br/>request limits")]
        A & L & E & S --> Pg[("PostgreSQL<br/>one database each")]
        A & L & E & V & S <--> K[["Kafka"]]
        E & V --> F[("File storage<br/>SeaweedFS")]
        A & L & E & V & S --> Tel["OpenTelemetry"]
        Tel --> Prom["Prometheus"] --> Alert["Alertmanager"]
        Prom --> Graf["Grafana"]
        Backup["Backup, daily and encrypted"] --> Pg
    end

    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class G,Dash,A,L,E,V,S,Redis,Pg,K,F,Tel,Prom,Alert,Graf,Backup built
    class Proxy planned
```

## At the launch: several computers

**Planned**, step 9. Every service keeps its state outside itself, so more copies can start behind the gateway.

| Part | From one to many | What decides the number |
| --- | --- | --- |
| Gateway, Accounts, Live, Rides | Two copies or more | Requests a second |
| Tracking | Copies share their own Redis, `places`, and each holds some live connections | Open connections |
| Vision | One worker for each processor, more when files wait | Length of the queue |
| Kafka | Three brokers, each message kept on two or more | Safety, not speed |
| PostgreSQL | One main and one follower for each group of services. Payments and Identity move first | Size and rights |
| File storage | Several volumes, and a copy in a second place | Video size |

The expected number of users and trips is still open (REQ-342). The load test in step 9 uses that number.

## When something fails

| What stops | What the rider notices | How it recovers |
| --- | --- | --- |
| Internet on the phone | Nothing for saved holes. The app shows what needs internet | Missed changes are fetched at once |
| Gateway or whole server | Warnings go on. Booking and chat wait | The phone asks again with growing pauses |
| Accounts | Signed-in people go on. New sign-ins wait | Others use their own copies of rights and settings |
| Kafka | Nothing at first. New holes and receipts come later | Messages wait in the outbox |
| Vision or file storage | Reports without files still work | Files wait on the phone or in the queue |
| Map company | Warnings go on, the map shows no background | The test map is shown, or the other provider is chosen |
| Payments or bKash, **planned** | Cash works. An open payment shows "waiting" | It is asked again until clear |
| Signal receiver, **planned** | A bike shows "Last seen" with its time | Some trackers keep their signals and send them later |
| Tracking, **planned** | The trip goes on without the live place | The phone sends the missed path afterwards |

## Security

The rules behind this are in [Security](security.md).

```mermaid
flowchart LR
    Phone["Phone or browser"] -->|HTTPS| G["Gateway<br/>limits, size, version,<br/>stop for large copies"]
    G -->|token checked again| S["Service<br/>right for each command"]
    S --> D[("Own database<br/>own secrets")]
    S --> R["Record of the action"]

    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    class Phone,G,S,D,R built
```

| Topic | How | State |
| --- | --- | --- |
| Phone numbers | Encrypted, with a protected form for search | Built |
| Staff | Password, second step, roles, and a record of each action | Built |
| Costly requests | Sign-up, sign-in and ride results are also counted for each internet address | Built |
| Sign-in codes | A limit for each number, each phone and everybody together, also when asked at the same moment | Built |
| Copies of people's data | The gateway stops a person after 1000 records in an hour and sends an alert | Built |
| Uploaded files | Opened in a closed process without keys and without any network | Built |
| Databases | Each service has its own name, password and database, and can't open another one | Built |
| Programs | Run without rights over the computer, each only on the networks it needs | Built |
| Libraries | Known weaknesses are looked for with every push and every night | Built |
| Attacks on the running system | `SecurityChecks` tries them with every push | Built |
| Own data | A person can read, download and delete it (REQ-142, 143) | Built |
| Identity papers | Own service, own storage and own key (REQ-346) | Planned |
| Payment data | Card numbers stay with the payment company, which gives us a safe code (REQ-491) | Planned |
| Company account | Two admins for each change, encrypted number, every movement recorded (REQ-490) | Planned |
| Bike trackers | Own entry without a way into other services, no command to a bike, and each place seen only by its owner (REQ-526, 528) | Planned |

## Watching and backups

- Each service sends health, numbers and traces. Alerts reach the owner when a service, the messages, the file checks or warnings on many phones fail (REQ-146).
- Databases are copied every day, encrypted, and a test restores them (REQ-145). A second place and a copy of the files are still missing.
- The public status page runs apart from this system (REQ-351). The apps read its [status file](page-states.md#when-the-main-system-is-down) when the gateway doesn't answer. **Planned.**

## How a change goes live

```mermaid
flowchart LR
    Commit["Commit<br/>rule check"] --> Push["Push of a feature branch"]
    Push --> Checks["GitHub checks<br/>rules, tests, apps, images"]
    Checks --> Main["Merge into main"]
    Main --> Test["Tester, then owner"]
    Test --> Live["Servers<br/>old and new version side by side"]
    Test --> Stores["App stores<br/>small group first"]

    classDef built fill:#d7f5dd,stroke:#1a7f37,color:#0b2e13
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Commit,Push,Checks,Main built
    class Test,Live,Stores planned
```

A database change is made in two steps: first add the new form, and remove the old one only when no running version uses it.
