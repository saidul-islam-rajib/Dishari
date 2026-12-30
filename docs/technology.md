# Technology

One written choice for every tool (REQ-133). Each tool sits behind a boundary, so it can be replaced without rewriting the parts around it.

## Server

| Need | Choice | Why | How it is replaced |
| --- | --- | --- | --- |
| Services | ASP.NET Core on .NET 10 | Decided in REQ-426. Long-term support until 14 November 2028. | Services meet only through HTTP and Kafka, so one service can move to another platform alone. |
| Messages between services | Apache Kafka | Decided in REQ-425. Keeps messages while a service restarts. | `Platform.Messaging` holds the only Kafka code. |
| Outbox and inbox | Wolverine 6 | MIT licence, works with Kafka, PostgreSQL and EF Core 10. Version 7 needs a PostgreSQL driver that EF Core 10 can't use, so it comes with the next .NET version. | Services publish through our own interface in `Platform.Application`. |
| Data | PostgreSQL with PostGIS, one database for each service | Reliable records and fast search by location. | Repositories are interfaces in the Application layer. |
| Data access | EF Core | Migrations, optimistic locking and good PostgreSQL support. | Only Infrastructure projects refer to it. |
| Shared fast data | Redis | Request limits and short-lived state across several copies of a service. | Used behind our own interfaces. |
| Pictures and videos | SeaweedFS through the S3 protocol | Runs on our own computers. Apache 2.0 licence. | Behind our own file interface. Any S3 storage works with other settings. |
| Sign in and tokens | ASP.NET Core Identity and OpenIddict | Proven tools for login and encryption. Apache 2.0 and MIT licences. | Other services only check standard OpenID Connect tokens. |
| Checks on input | FluentValidation | Clear rules that are tested alone. Apache 2.0 licence. | The command pipeline calls our own validation step. |
| Gateway | YARP | Runs inside ASP.NET Core and reads its routes from configuration. MIT licence. | Clients know only the gateway address. |
| Running it locally | Aspire | Starts every service from the current source with one command. MIT licence. | Used only on a developer machine. Production uses containers. |
| Monitoring | OpenTelemetry, Prometheus, Alertmanager and Grafana | Open standards, not tied to one company. | Services send OpenTelemetry data to any address set in configuration. |

## Dashboard

| Need | Choice | Why | How it is replaced |
| --- | --- | --- | --- |
| Pages | React with TypeScript, built by Vite | Large choice of map and table tools, and strict types. | The dashboard uses only the gateway API. |
| Server data | TanStack Query | Caching and retries without our own code. | Used inside feature hooks. |
| Rules and format | Biome | One fast tool that also refuses texts written into pages. MIT licence. | It only reads the code. |
| Languages | i18next | Texts live in files, so a language is added as a file (REQ-111). | Text keys stay the same. |
| Letters | Barlow, and Hind Siliguri for Bangla | Easy to read at a glance on a moving bike. Open Font License, and part of our own files. | Named in `config/design.json`. |
| Icons | Lucide | One calm style for both apps. ISC licence. | All icons are lines in `config/icons.json`. `pnpm icons <name>` adds one. |

The browser keeps the long sign-in token in a cookie that page code can't read, and the short one only in memory. A strict content policy is sent with every page.

The map is chosen by the `maps.provider` setting. Google is first and gets its key from the settings, not from the code. A test map is shown whenever the key is missing or wrong, or the map company doesn't answer. The content policy for Google follows [its guide](https://developers.google.com/maps/documentation/javascript/content-security-policy) without `unsafe-eval`, and must be tried with the real key before launch.

## Phone apps

| Need | Choice | Why | How it is replaced |
| --- | --- | --- | --- |
| Shared code | Kotlin Multiplatform with Compose Multiplatform | One code base for Android and iPhone (REQ-107, 108), with direct access to background GPS, sound and vibration on each. | Domain code has no screen code, so either app can get native screens. |
| Connection | Ktor client | Works on both systems. | Behind an API interface in the shared code. |
| Map | Google Maps first, chosen by a setting | Decided in REQ-431. | A map adapter with a test map. OpenStreetMap is another adapter. |

## Pothole model

| Need | Choice | Why | How it is replaced |
| --- | --- | --- | --- |
| Language | Python | Decided in REQ-426. | It meets the other services only through Kafka. |
| Model | Chosen by score on our hidden roads (REQ-445) | No model is chosen before it is measured. | A model file with a version, and one tap to return to the old one (REQ-090). |
| Models compared | [RF-DETR](https://github.com/roboflow/rf-detr) and [D-FINE](https://github.com/Peterande/D-FINE) with weights learned from COCO only | Among the best fast models in December 2026, and both have the Apache 2.0 licence. YOLO26 has the AGPL licence, so it isn't in our code. | One class for each model in `training`. |
| Running a model | ONNX Runtime | It runs every compared model without its training code. | One class in `vision/imaging`. |

## Vision service

| Need | Choice | Why | How it is replaced |
| --- | --- | --- | --- |
| Language and packages | Python 3.13 with uv | Every picture tool and model has a Python version, and uv locks all of them. | It meets the other services only through Kafka and the file storage. |
| Opening and writing files | [Pillow](https://python-pillow.github.io) with pillow-heif for pictures and [PyAV](https://pyav.basswood-io.com) for videos | They read every form a phone makes. Permissive licences; the PyAV package brings FFmpeg with x264, which is under the GPL. That is fine on our own server, and needs a look before the image is given to others. | Two files in `vision/imaging`. The video encoder is a setting. |
| Finding faces | [YuNet](https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet) with OpenCV | It finds a face of about 15 pixels in some 50 ms, without a graphics card. The model has the MIT licence and OpenCV the Apache 2.0 licence. | One class in `vision/imaging/finding.py`. The model file and its limits are settings. |
| Finding number plates | YOLOv9 weights of [open-image-models](https://github.com/ankandrew/open-image-models) with ONNX Runtime | A ready model that also finds Bangla plates. The code has the MIT licence; the licence of the weights has to be cleared before launch, so the repository holds only their address and checksum in `models.toml`. | One class in `vision/imaging/plates.py`. |
| Judging indecent pictures | [OpenNSFW](https://github.com/yahoo/open_nsfw) weights with ONNX Runtime | It gives one score in about 12 ms, so every frame of a video is judged. BSD licence. | One class in `vision/imaging/decency.py`. The limit is a setting. |
| Rules, format and types | Ruff and mypy | Fast, strict and open. MIT licences. | They only read the code. |

## Tests

| Need | Choice |
| --- | --- |
| Server | xUnit, Shouldly, NSubstitute and Testcontainers with real PostgreSQL, Kafka and Redis |
| Dashboard | Vitest and Playwright, with axe for accessibility |
| Vision service | pytest and Testcontainers with the real Kafka and file storage |
| Phone apps | Kotlin test, and Compose UI tests |
| Load | k6 |

## Google Maps terms

Google's [service terms](https://cloud.google.com/maps-platform/terms/maps-service-terms) don't allow route results from its Routes API or Navigation SDK on another company's map. Coordinates from them may be kept for at most 30 days. The map, place search and routes therefore switch together, and saved holes use only our own data (REQ-431, 432).
