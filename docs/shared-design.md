# Step 3c: one shared design for every screen

These ten tasks redesign every screen of the dashboard and both phone apps from the prototype, as the owner decided on 29 December 2026: the best screens we can make, nothing fixed inside a screen, and every part reusable, replaceable and dynamic (REQ-452, 453).

## Defaults

| Topic | Default |
| --- | --- |
| One source | `config/design.json` holds every colour, text size, space, corner, touch size and font. The dashboard and both phone apps read the same file, so one change there changes every screen. |
| Names, not numbers | A screen asks for `space.small` or `main`, never for a number or a colour. |
| Layers | Screens use shared parts, shared parts use the design file. A screen never styles itself. |
| Letters | Barlow for text and Hind Siliguri for Bangla. Both are part of our own files, so no other company sees who opens a page. |
| Icons | Lucide. Danger icons that Lucide lacks are our own drawings, in one file for both apps. |
| Colours with a meaning | Green is the brand and the main action, yellow is a danger, red is only for emergencies, errors and blocking, blue is information and the person's own place. A colour is never the only sign of a meaning. |
| Danger sign | Always a yellow diamond with the icon of the danger, on the map, in lists and on the full screen. |
| Readable | Text has a contrast of at least 4.5 to 1 in the light and the dark look. The smallest text is 14, and people can make all text up to twice as large. |
| Touch | Everything a person presses is at least 48 high on the phone and 44 on the dashboard. |
| While riding | One very large message and nothing that needs a touch, except ending the ride. |
| Ride screen | It opens by itself when a ride starts. While nothing is near, one button shows the map, so a passenger can still use the app. A warning always fills the screen, also over the map. |
| Lanes on the ride screen | The road shows no own lane, because an ordinary phone can't tell the lane for sure. |
| Screen during a ride | A person with the phone on a mount can keep the screen on. It is off at first, because a lit screen in a pocket can be pressed by accident. |
| Only what works | A page of the prototype appears when its function exists. No empty pages and no sample numbers. |

## Tasks

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 1 | One design file for both apps | REQ-452, 453 | Contrast of every pair in both looks, a missing name, both looks have the same names | A colour changed in one file changes in both apps |
| 2 | Letters and icons | REQ-452 | Bangla letters, an icon that doesn't exist, every danger type has an icon, page rules allow our own letters | Both apps show our own letters and icons |
| 3 | Shared parts of the dashboard | REQ-452, 453 | Each part by keyboard, long words, no rows, both looks | Every page is built from the same parts |
| 4 | Frame, menu and sign-in of the dashboard | REQ-452 | Small screen, rights that hide a group, twice as large text | The menu has groups and icons and works on a phone |
| 5 | Pages of the dashboard | REQ-452, 453 | Every page keeps its tests, accessibility check in a real browser | Every page follows the prototype |
| 6 | Shared parts of the phone apps | REQ-452, 453 | Both looks, largest text, long words, screen reader names | Every phone screen is built from the same parts |
| 7 | Map and riding on the phone | REQ-452 | Nothing to touch in a warning, largest text, no location right, ride without a map | A warning fills the screen and can be read at a glance |
| 8 | First use, sign-up, account and settings on the phone | REQ-452 | Each way to sign up, back, turned phone, half-typed text | The screens follow the prototype |
| 9 | Reports, collecting and notes about warnings on the phone | REQ-452, 481 | No warnings yet, a silent pass, waiting files, no internet | A rider sees what the app noted on a ride |
| 10 | A check that refuses fixed values | REQ-452, 453 | Fixed text, colour, size and letter in a screen, on the dashboard and the phone | The build stops when a screen breaks the rule |

## Exit check

- [x] One change in `config/design.json` changes the dashboard and the phone app.
- [x] No screen holds a fixed text, colour, size or letter, and the build proves it.
- [x] Every page passes the accessibility check in both looks.
- [x] A warning can be read at a glance, and nothing in it needs a touch.
