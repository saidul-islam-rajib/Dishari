# Dishari

Dishari (দিশারী, "the one who shows the way") is a safety-first ride-sharing platform for Bangladesh. It combines bike and car rides with real-time pothole and road-hazard warnings, using computer vision, rider reports and live maps to make every trip safer, more comfortable and more trustworthy.

> **Status: development of step 4, the pothole model.** The owner approved the start on 29 December 2026. Follow the tasks in [Step 4: the pothole model](docs/pothole-model.md).

## Why it exists

A small hole on a smooth road can make a motorbike rider lose control beside a bus, a truck or a CNG. The rider often sees it too late. Dishari warns riders **200 to 400 m before** a known danger, so they can slow down gently instead of braking hard or swerving.

Read more in [Motive and problems](docs/vision.md).

## What it will do

| Part | What the user gets |
| --- | --- |
| **Road warnings** | Voice, text or vibration before potholes, floods, rail crossings, speed breakers, roadworks and other dangers. Saved warnings work without internet. |
| **Pothole map** | Holes found from video, phone movement and rider reports. A person reviews them before they warn anyone. |
| **Rides** | Bike, car and CNG rides with a clear price, live tracking, chat, calls and ratings. |
| **Safety and support** | A 999 button, a check after a suspected crash, emergency contacts, trip sharing and support tickets. |
| **Admin dashboard** | Hole review, roles, prices, rider fees, service areas and live monitoring. |

Food, parcels, an online shop and similar services are out of scope for now. The design must let them be added later without breaking what already works.

## Decided technology

| Part | Choice |
| --- | --- |
| Phone apps | Kotlin Multiplatform with Compose Multiplatform, for Android and iPhone. Android is built first until the owner decides which one opens first |
| Main server | ASP.NET Core Web API on .NET 10 |
| Dashboard | React with TypeScript |
| Data | PostgreSQL with PostGIS for each service, and Redis |
| Pothole model | Python |
| Structure | Microservices, with Kafka for messages between them |
| Map | Google Maps by default. OpenStreetMap comes later, chosen by a setting |

Every choice, its reason and its replacement path are in [Technology](docs/technology.md). Hosting, the payment company and the final pothole model are still open. See [open decisions](docs/planning.md#open-decisions).

## Documents

| Document | What is in it |
| --- | --- |
| [Motive and problems](docs/vision.md) | Why we build this, who it is for, the problems it solves and its limits |
| [Approach](docs/approach.md) | How warnings work, how holes are found and checked, and how we use mathematics |
| [Architecture](docs/architecture.md) | The whole system in diagrams: services, flows, data, messages and running it, each marked built or planned |
| [Technology](docs/technology.md) | Every chosen tool, why it was chosen and how it can be replaced |
| [Planning](docs/planning.md) | Phases, build order, risks and open decisions |
| [Step 1: foundation](docs/foundation.md) | The 40 tasks, the solution structure and the exit check |
| [Step 2: hole map and warnings](docs/hole-map.md) | The 40 tasks, how a warning is decided and the exit check |
| [Step 3: collecting and review](docs/collecting-and-review.md) | The 40 tasks, the path of a file and the exit check |
| [Step 4: the pothole model](docs/pothole-model.md) | The 20 tasks, how two models are compared, and what only the owner can bring |
| [Step 3a: warnings in the own lane](docs/lane-warnings.md) | The ten tasks, how a lane is found and the exit check |
| [Contributing](docs/contributing.md) | How to set up a clone, build, test and follow the rules |
| [Requirements](docs/requirements/README.md) | Every published requirement with a story, a check and a status |

## Safety notice

Dishari lowers risk but can't prevent every crash. Silence never means that the road is safe. Riders must not touch the phone while riding, and must follow the law and the road in front of them.

## Credit

Dishari is a project by [Team Sober](https://team-sober.com/), which owns it and is responsible for it.

## Licence

[MIT](LICENSE), copyright 2026 Team Sober
