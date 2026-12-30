# Planning

**Current phase: development, [step 6](rides.md). The code of [step 1](foundation.md), [step 2](hole-map.md), [step 3](collecting-and-review.md), [step 4](pothole-model.md) and [step 5](emergency-and-support.md) is finished and waits for the tester.** The owner approved the start on 29 December 2026 and asked for the recommended option to be used wherever something is unclear. No dates are set.

## Phases

| Phase | What happens | Ends when |
| --- | --- | --- |
| 1. Requirements | Collect and agree on everything the app must do. | The owner says the list is final. |
| 2. Planning | Choose the tools, build order, dates, tests and costs. | The owner approves the plan. |
| 3. Development (now) | Build and test in small steps, first with test data and slow, safe rides. | Every check for the launch scope passes. |
| 4. Launch | Legal checks, a small group of riders, then more people. | The owner approves the public launch. |
| 5. Real road data and improvement | Collect more, improve the model and fix live problems. | Ongoing. |

The owner is asked again only for something that can't be done without them, such as an account, a key, a payment or the public launch.

## Build order

Road warnings come first because they are the main safety goal, and rides need the same map, accounts and dashboard.

| Step | Build | Finished when |
| --- | --- | --- |
| 1. Foundation | Accounts, roles, settings, dashboard shell, map adapter, monitoring and backups. Changed on 29 December: sign-up codes by WhatsApp first, then SMS or email, set by admins (REQ-454) | A role can be added and limited, a setting can be undone, and a backup can be restored |
| 2. Hole map and warnings | Holes added in the dashboard, offline map, and voice, text and vibration, on Android first and then iPhone. Changed on 29 December: 200 to 400 m ahead, and only the rider's own lane when the phone is sure (REQ-001, 003, 004) | At least 9 of 10 saved holes in the rider's lane on the test route warn 200 m or more ahead, also at 50 and 60 km/h, with the phone in a pocket and offline (REQ-001) |
| 3. Collecting and review | Staff video, uploads, blurring, review queue, rider reports and misuse limits | A hole filmed on a ride reaches the map after review, and no unchecked picture is visible |
| 4. Pothole model | Labelling, training, comparing models and measuring on hidden roads | At least 95 of 100 warnings are correct in each condition tested (REQ-084) |
| 5. Emergency and support | 999 button, crash check, emergency contacts and support tickets | Every emergency path works in a test without internet, where the requirement asks for it |
| 6. Rides, with [rider papers](identity.md) first | Rider profile and checks, booking, a chosen rider, matching, fares, fees, tracking, changing and [cancelling](architecture/cancelling.md), chat, calls, profiles, ratings, ride history, saved places and safety tools. Then finding a parked bike with a [tracker](architecture/bike-tracker.md) (REQ-521 to 528), and the maps of [visited places](architecture/visited-places.md) (REQ-544, 545) | Complete trips work with pretend people and money (REQ-343) |
| 7. [Payments](payments.md) and complaints | Company account first, then cash, payment partner, ride packages, payouts, refunds and the money of fines, then event discounts, free rides and points, and the daily money check | All test money matches at the end of each day, and a repeated message changes nothing (REQ-329, 483, 488) |
| 8. Live vehicles | Other active rides on the map without names (REQ-494), and nearby bikes, buses, trucks and others from the front and behind | Tests with several phones warn only for real danger (REQ-116, 421) |
| 9. Launch check | Law, privacy, security, load, battery and supported phones | The owner, the tests and the legal check all say yes |
| After launch | Services marked Later | The owner brings them into scope |

What steps 1 to 5 left out is built before step 6, see [Step 5a](left-over-work.md). The changes to steps 1 and 2 are built right after step 3, the warnings first. The features approved on 30 December have their step in [More features](architecture/more-features.md#where-each-one-belongs). In step 6 all test riders are free, so that rides don't wait for the packages of step 7 (REQ-450). The shared frame for [loading, bad network and pages that aren't available](architecture/page-states.md) (REQ-546, 547) comes first in the app work of step 6, so that all new pages are born with it, and the pages built before get it in the same task. Maintenance and the status file come before launch.

Two rules apply to every step:

- Safety, privacy and security checks are part of the step. They are not left to the end.
- Work that needs outside approval, such as map terms, licences and payment partners, is checked early so that it doesn't block a finished step.

## Checks before launch

- [ ] The owner says that the requirements are final.
- [ ] The open decisions below are answered.
- [ ] Google Maps prices and terms are checked for live navigation and for saving map data (REQ-431).
- [ ] The licence of each possible pothole model is checked (REQ-081, 445).
- [ ] The ride-sharing rules are checked again with BRTA, because they were under review in December 2026 (REQ-209).
- [ ] The law on automatic warnings and earphones is checked (REQ-123).
- [ ] The law on reporting by voice while riding (REQ-496) and on sound recording during a trip (REQ-499) is checked. Both stay switched off until then.
- [ ] The licence for vehicle tracking is settled. Until then, bike trackers work only for test accounts (REQ-523).
- [ ] Both phone apps are attacked on real phones, and every serious problem is repaired (REQ-533).
- [ ] An outside company has attacked the app, and every serious problem is repaired (REQ-534). The owner sees the prices before anything is paid.
- [ ] The load test with the expected number of users passes (REQ-530).
- [ ] The four steps after a theft of data are practised once.
- [ ] The expected number of users, trips and requests is set (REQ-342).
- [x] The build order is approved.
- [ ] The launch date is approved.

## Open decisions

### For the owner

| No. | Question | Used until answered |
| --- | --- | --- |
| 1 | Are vehicle rentals, the full wallet and the map service for other businesses for now or later? | Nobody starts them. Paying for a ride works without the full wallet. |
| 2 | How close must two reports be to count as the same hole? | Rider reports join within 10 m. Holes within 5 m show as one place. |
| 3 | How many riders are needed to report a road block? | 2, configurable. |
| 4 | May video be kept forever? | Only video that is already blurred. |
| 5 | Which places does each service cover? | Road warnings in Dhaka only. Rides start in Dhaka, and car trips can go to other cities. |
| 6 | Should the sound of calls be recorded? | No. Only the time and length are saved. |
| 7 | While manual review is on, do holes from three different riders also wait? | Yes. |
| 8 | Does the flooded-road warning stay, although finding hidden holes is out of scope? | Yes. |
| 9 | What must be ready first, and by when? | No date is set. |
| 10 | Which app opens first, Android or iPhone? | Android is built first. |

### For later steps

The app language, dashboard tools and database are chosen in [Technology](technology.md).

| Topic | What decides it |
| --- | --- |
| Pothole model | Score on our hidden roads, speed and licence |
| Hosting and storage | Cost, privacy law, and video size |
| Weather company (REQ-506) | Accuracy for Dhaka, price, and answers for small areas |
| Bike tracker | Tests with one 4G device: an alert at one foot of movement, setup, battery use and approval of the model |
| Payment company | Licence, bKash and card support, refunds and payouts |

## Main risks

| Risk | How we lower it |
| --- | --- |
| Too many false alarms, so riders stop listening | Manual review, silence when unsure, and a limit on false alarms (REQ-016, 422, 428) |
| GPS is wrong between buildings or under the metro line | Measure the error first, and stay silent when the road is unclear (REQ-069, 070, 075) |
| Android stops the app in the background | Detect it and tell the rider before the ride (REQ-140) |
| Not enough of our own pictures, mainly at night and in rain | Plan collection early, and report results separately for each condition. Staff collect only by day in dry weather, so test data for night, rain and fog needs its own plan. |
| Map prices or terms don't fit | Check them in planning, and keep the map replaceable (REQ-431) |
| The scope is large | Build in the order above, and finish each step before the next |
| Law or licence changes | Check again before building, and keep the service off until approved (REQ-209, 363) |
| Personal data leaks | Collect less, separate identity papers, encrypt, and have a leak plan (REQ-144, 245, 346) |
| Live vehicle warnings need many users | Build them after the main warnings, and never suggest the road is clear (REQ-114, 116) |
