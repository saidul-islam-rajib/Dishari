# Technology

[All requirement areas](README.md)

## REQ-424: Microservices that make new features easy to add

**Status:** In development · **Agreed:** Decided

The system is made of separate services, so anything new, such as food or parcels, can be added later without breaking what already works. Suggested way: start with about four services: accounts and admin; rides, fares and payments; live location, chat and warnings; pothole detection. Each one keeps its own data.

**Example:** The food service is added later. The developer agent builds it as a new service, and Karim's rides and warnings continue without a break.

**How to check:** A small new test service is added without changing the code of the others, and all earlier tests still pass. When one service is stopped, the others still work.

## REQ-425: Kafka carries messages between the services

**Status:** Undeveloped · **Agreed:** Decided

Suggested way: used for work that can wait a moment, such as checking a new picture. Warnings on the phone never wait for Kafka, because saved holes work without internet, as in REQ-093.

**Example:** Karim sends a picture of a hole while the detection service is restarting. Kafka keeps the message, and the picture is checked a minute later.

**How to check:** A service is stopped and started again in a test. No message is lost, and none is handled twice. Phone warnings still work while Kafka is off.

## REQ-426: ASP.NET Core for the main server, Python for the pothole model

**Status:** Ready to test · **Agreed:** Suggested, then approved

Accounts, rides, fares, payments, chat, reports and admin use ASP.NET Core Web API on .NET 10. Only the pothole model uses Python.

**Example:** Karim uploads a picture. The main server saves it, the Python service finds the hole, and Sadia sees the result in the dashboard.

**How to check:** A picture sent through the main server is checked by the Python model, and the result comes back to the app.

## REQ-431: Choose Google Maps or OpenStreetMap in the settings

**Status:** In development · **Agreed:** Decided

Google Maps is the default, and everything is built and tested with it first. OpenStreetMap is added and tested step by step after that. Changing the setting to OpenStreetMap must work, so the map is not fixed in the code. Suggested way: only admin can change it. The map, place search and routes change together, because Google's terms limit using its results on another company's map. Check both companies' terms and prices in planning.

**Example:** The team builds and tests everything with Google Maps. Later the admin changes the setting to OpenStreetMap. Karim sees a different map, but the same holes and the same warnings.

**How to check:** First, every map test passes on Google Maps. Then admin changes the setting to OpenStreetMap, the test phone shows it without a new app version, and the same tests pass.

## REQ-432: Holes and their pictures appear only on our own map

**Status:** Ready to test · **Agreed:** Decided

They are shown inside this project's app and dashboard, and are never added to the public Google Maps. Suggested way: holes stay in our own database and are drawn on top of the chosen map (REQ-431). Warnings use this saved data, so they don't depend on the map company.

**Example:** Sadia approves a hole with its picture. Karim sees it in our app. A person who opens the normal Google Maps doesn't see it.

**How to check:** The same test holes and pictures appear in the right place on both maps. Nothing is sent to Google Maps or OpenStreetMap as a public change.

## REQ-453: UI parts are reusable, replaceable and dynamic

**Status:** Ready to test · **Agreed:** Decided

Nothing in the UI is hard-coded. Suggested way: texts, colours, sizes, icons, limits and menus come from one shared design file, the language files or the settings. Each button, card or form is built once and used everywhere.

**Example:** Rafi wants a new green for all main buttons. The developer changes it in one place, and every screen shows the new colour. Later the team replaces the ride card, and no other screen breaks.

**How to check:** Changing one colour, text or button in its one place changes it on every screen. An automatic check finds no fixed text or colour inside a screen.
