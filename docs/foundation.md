# Step 1: foundation

Step 1 is 40 tasks, one commit each, pushed in four groups of ten. It ends with working accounts, roles, settings, a web dashboard, Android and iPhone app shells, a replaceable map, monitoring and tested backups.

## Defaults

| Topic | Default |
| --- | --- |
| Tools | The list in [Technology](technology.md) |
| Server design | One service, Accounts, behind a gateway. The other services in [Architecture](architecture.md) arrive in their own steps. |
| App name | Code uses the neutral prefix `Platform`. The name Dishari sits in one branding file, so it can change easily (REQ-247). |
| Hosting | Not needed in this step. Everything runs in containers and in tests. |

## Solution structure

```text
config/                      branding, languages, default settings, rule lists
src/
  BuildingBlocks/
    Platform.Domain          entities, value objects, domain events
    Platform.Application     commands, queries, validation, permission checks
    Platform.Messaging       outbox, inbox, Kafka adapter
    Platform.ServiceDefaults health, telemetry, configuration, version
  Services/
    Accounts/
      Platform.Accounts.Domain
      Platform.Accounts.Application
      Platform.Accounts.Infrastructure
      Platform.Accounts.Api
      Platform.Accounts.Contracts
  Gateway/Platform.Gateway
  AppHost/                   starts everything locally from source
web/admin/                   React dashboard
mobile/
  shared/                    shared Kotlin logic and screens
  androidApp/
  iosApp/
deploy/                      containers, monitoring, backup
tools/                       rule checker
tests/                       architecture, contract, end-to-end, load
```

- **Clean architecture:** Api and Infrastructure depend on Application, which depends on Domain. Domain depends on nothing outside Platform.Domain.
- **DDD:** Accounts has four separate parts: Identity, Access, Settings and Audit. Each has its own database schema, so any of them can become its own service later.
- **Microservices:** services share only Contracts, through Kafka or an API. No service reads another's database.
- **Dynamic by design:** each service publishes its own list of settings and permissions. The dashboard builds its pages from those lists, so a new service needs no dashboard change.
- **Replaceable parts:** the map, SMS, voice call, storage, clock and message queue each sit behind an interface with a test version.

## Tasks 1 to 10: groundwork

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 1 | Written plan and tool choices, and a clean .gitignore | REQ-133 | Links and requirement numbers in docs are valid | Every chosen tool has a reason and a replacement path |
| 2 | Solution folders, central package versions, format and warning rules, test projects | REQ-424 | Build with warnings as errors, on a clean clone | One command builds everything |
| 3 | Rule checker for code comments, unfinished work markers, banned words, secrets and fixed addresses | REQ-118 | A file breaking each rule fails, text inside strings passes, generated third-party files are listed as exceptions, and banned words come from outside the repository | A bad commit is refused before it is made |
| 4 | Architecture tests | REQ-424 | A sample wrong dependency fails: Domain to Infrastructure, service to service, Api to database | Breaking a layer fails the build |
| 5 | Shared domain base: entity, value object, event, result, clock, identifier | REQ-424 | Equality, empty values, event order, time at midnight and across time zones | Full coverage of the base types |
| 6 | Command and query pipeline: validation, permissions, transactions, one error format | REQ-103 | Several errors at once, no permission, cancelled request, failure halfway rolls back | Every error has a code and a translatable text key |
| 7 | Kafka messaging with outbox and inbox | REQ-425 | Kafka off then on, same message twice, wrong order, a broken message is set aside, crash after saving | No message is lost or handled twice |
| 8 | Service defaults: health, logs, traces, checked configuration, version address | REQ-146 | Missing or invalid configuration stops the start with a clear reason, and secrets never appear in logs | Each service reports its exact commit |
| 9 | One-command local run from source | REQ-424 | A changed file is rebuilt, an old container is refused, a busy port gives a clear message | The running version always equals the working copy |
| 10 | GitHub checks: build, tests, coverage, rules, container images | REQ-118 | A failing test, a rule break and low coverage each block the check | All checks are green on the first push |

## Tasks 11 to 20: settings and accounts

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 11 | Settings with type, safe default and limits | REQ-101, 102 | Lowest and highest value, just outside each, wrong type, empty, unknown setting | An unsafe value is refused |
| 12 | Settings history and undo | REQ-102 | Undo twice, undo after a limit changed, two admins saving together | Any change can be undone and shows who made it |
| 13 | Settings delivery to services and apps | REQ-101 | Nothing changed, missed update, service restarts, a private setting never reaches an app | A change arrives without a new app version |
| 14 | Audit record of who did what, when and why | REQ-106, 183 | Editing or deleting a record is refused, missing reason, failed action is also recorded | Every admin action so far has a record |
| 15 | Guest phones with a random install ID | REQ-109, 110 | Same phone twice, changed network, reinstall, copied or malformed ID | A phone works without an account and no IP address is its identity |
| 16 | Phone sign up with a code, and encrypted phone numbers | REQ-144, 185, 248 | Wrong, expired and reused code, too many tries, number formats, same number twice, two requests together | Number confirmed, and unreadable in a database copy |
| 17 | Code by SMS, then by call or another way, with pretend senders | REQ-343, 358 | SMS off, both off, slow sender, resend too soon, details already typed are kept | A new user signs up with SMS off |
| 18 | Sign-in sessions and tokens | REQ-144 | Expired and stolen token, reused refresh token, sign out one phone or all, clock difference | A signed-out phone loses access at once |
| 19 | Account recovery after a lost phone or changed number | REQ-250 | Number now belongs to someone else, both phones try together, recovery stopped halfway | The old phone can do nothing |
| 20 | Roles and permissions as data | REQ-103 | Role in use is deleted, role with no permission, last owner can't be removed, change applies to open sessions | A new role can do only its chosen actions |

## Tasks 21 to 30: staff, gateway and dashboard

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 21 | Staff accounts with two-step login, first owner set-up and blocking | REQ-104, 144 | Wrong and reused code, lost second step, second first-owner attempt, blocked while signed in | A blocked staff phone loses access at once |
| 22 | One account with several roles | REQ-249 | Switch role, role not approved, role removed while in use | One person switches without a second account |
| 23 | Terms for each user type, and consent records | REQ-121, 125, 251 | New terms version, consent withdrawn, refused, offline answer sent later | The version and time of every answer are kept |
| 24 | See, download and delete my data | REQ-142, 143 | Delete twice, download during delete, data in every part, sign up again after deletion | No personal data is left after deletion |
| 25 | Gateway with routes, request limits and lowest app version | REQ-148, 174, 181 | One phone flooding, limit exactly reached, old app, service behind it is off | Others aren't slowed by the flood |
| 26 | Dashboard shell: sign in, menu by permission, language files | REQ-100, 111 | No permission, expired session, missing text, second language, direct link to a closed page | Only authorised staff get in, and no text is fixed in code |
| 27 | Staff and role pages | REQ-103, 104 | Empty list, 100 staff, long names, two admins editing the same role | A role can be added and limited from the browser |
| 28 | Settings pages built from the service lists, with history and undo | REQ-101, 102 | Every setting type, limit errors, undo, new setting appears by itself | A setting can be changed and undone from the browser |
| 29 | Audit page, large text and screen reader support | REQ-106, 183, 255 | Filters, no results, many pages, keyboard only, largest text | The main tasks work by keyboard and screen reader |
| 30 | Dashboard map through the map adapter, Google first | REQ-431, 432 | Missing key, map company down, no points, switch to the test map | The setting changes the map with no code change |

## Tasks 31 to 40: apps, monitoring and backup

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 31 | Shared app code, Android and iPhone shells, iPhone check on GitHub's Macs | REQ-107, 108 | Both apps build and open, rotation, app closed and reopened by the phone | Both apps open on a test phone or simulator |
| 32 | Name, colours, languages and text size from single files | REQ-111, 247, 255 | Missing text, second language, largest text, dark mode, renamed app | One file changes the name everywhere |
| 33 | App connection, install ID, safe storage and saved settings | REQ-092, 110, 144 | Offline first start, internet lost halfway, damaged saved file, old settings | The app opens and explains itself without internet |
| 34 | First-use screens: limits, consent, location reason | REQ-121, 125, 137, 348 | Say no, change later in phone settings, close halfway, extra permission added by a library | Nothing is collected before a yes |
| 35 | Sign-up and sign-in screens | REQ-248, 250, 358 | No SMS, code typed late, offline, app closed while waiting | Sign up works, and guests can skip it |
| 36 | App map through the map adapter, Google first | REQ-431, 432 | No key, no Google services, no location permission, switch to the test map | The setting changes the map without a new app version |
| 37 | Supported phones and update notice | REQ-148, 238 | Lowest version, one below it, missing sensor, update needed while offline | An old app or phone gets a clear message |
| 38 | Monitoring and alerts | REQ-146 | Service, database and Kafka each stopped, short blip, alert when it recovers | Stopping a service sends an alert |
| 39 | Daily encrypted backup with a tested restore | REQ-145 | Damaged file, wrong key, full disk, restore to an empty system | Yesterday's copy restores and its data matches |
| 40 | Finish check: whole journeys, load and a new-service test | REQ-104, 343, 347, 424 | 100 staff together, large copy of user data is stopped and alerted, small new service added | The new service changes no existing one, and the exit check passes |

## Exit check

- [x] A role can be added and limited, and a setting can be changed and undone.
- [x] A backup is restored and compared.
- [ ] Both apps and the dashboard run against the latest code.
- [ ] The tester checks each requirement and the owner approves it before it is marked Developed.

Some requirements finish in later steps. Monitoring (REQ-146) also needs GPS and warning alerts from step 2. Staff misuse alerts (REQ-183) also need the review queue from step 3, and request limits (REQ-181) also need upload limits from step 3.

## How each task is done

1. Read the requirement and write its tests, corner cases included.
2. Build the smallest clean version that passes.
3. Run the rule checker and every affected test.
4. Make one commit.
5. After ten commits, run the full set of tests, push them together and read the GitHub checks. A fix for a failed check is pushed alone.

iPhone builds need a Mac, so they run on GitHub after a push.
