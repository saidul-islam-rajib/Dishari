# Cost, storage and dates

[All requirement areas](README.md)

## REQ-127: Track the monthly cost, with no fixed limit

**Status:** Undeveloped · **Agreed:** Decided

Replaces the limit of US$20 a month. Admin can still set an alert amount.

**Example:** Many new riders join and the cost goes up. The owner gets an alert at the amount set in the admin page, sees what is costing more, and decides what to do.

**How to check:** The admin page shows the monthly cost, and an alert comes at the amount admin set.

## REQ-128: Up to 3 TB of storage

**Status:** In development · **Agreed:** Decided

The owner can add more.

**Example:** Videos have filled 2.7 of the 3 TB. The owner sees a warning and adds a disk before anything is lost.

**How to check:** Storage use is shown, with a warning before it is full.

## REQ-129: Riders send short clips

**Status:** Ready to test · **Agreed:** Suggested, then approved

A 10-second clip or a few pictures around the hole, on Wi-Fi by default.

**Example:** Karim films for 30 minutes and passes one hole. The app sends only the 10 seconds around it, and waits for Wi-Fi.

**How to check:** A rider's upload never contains a full trip video.

## REQ-130: Requirements done by the end of December

**Status:** Undeveloped · **Agreed:** Decided

**Example:** On 31 December, the owner reads the list, answers the open questions and says it is ready. Planning can start.

**How to check:** The owner approves this list.

## REQ-132: The owner is the only rider until launch

**Status:** Undeveloped · **Agreed:** Decided

**Example:** A friend asks the owner for the app in January. The answer is "after launch", because only the owner tests it now.

**How to check:** No other rider gets the app before launch.

## REQ-133: Python, an Android app and an iPhone app, with the other tools chosen after the requirements

**Status:** In development · **Agreed:** Decided

Python, an Android app and an iPhone app are chosen. Python is for the pothole model. The main server uses ASP.NET Core, see REQ-426. Chosen on 28 December: Kotlin Multiplatform for both apps, so they share code, React for the web dashboard, and .NET 10 with Kafka for the server. The database and other tools are written in the plan.

**Example:** The architect agent starts with Python, Android and iPhone, because these are decided. It then compares the other tools and writes down why each one was chosen.

**How to check:** A short written choice of every tool exists before development, and it works for Python, Android and iPhone.

## REQ-134: Free or paid app

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Free during testing. What riders pay after launch is a setting that can change at any time, see REQ-450.

**Example:** During testing the app costs nothing. Before launch, the owner decides whether riders pay, and that decision is written down.

**How to check:** The decision is written down before launch.

## REQ-161: Project files go only to the chosen work machine

**Status:** Undeveloped · **Agreed:** Decided

The owner names the machine. Files are written nowhere else.

**Example:** The planning agent finishes a plan. It waits until the owner names the work machine, and then saves it there.

**How to check:** No project file is found on any other computer.
