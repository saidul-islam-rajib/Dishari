# Riders and languages

[All requirement areas](README.md)

## REQ-107: Android and iPhone apps

**Status:** Ready to test · **Agreed:** Decided

Both are needed. Every design and tool must work for both from the start. Which one opens first isn't decided yet. Until then, Android is built first.

**Example:** Karim has an Android phone and Nila has an iPhone. Both install the app, ride the same road and hear the same warning.

**How to check:** The app installs and runs on a test Android phone and on a test iPhone.

## REQ-108: iPhone app

**Status:** In development · **Agreed:** Decided

Required, not only an idea for the future. It does everything the Android app does. Where Apple doesn't allow something, the list says what happens instead. Building it needs Apple's own tools and a developer account.

**Example:** Nila installs the app on her iPhone and gets the same warnings as Karim does on Android.

**How to check:** The same tests pass on an iPhone.

## REQ-109: Riders may use the app without registering

**Status:** In development · **Agreed:** Decided

The phone is identified instead.

**Example:** Karim installs the app and rides without making an account. He still gets warnings and can report holes.

**How to check:** An unregistered rider can get warnings and report.

## REQ-110: Identify phones by a random install ID, not IP

**Status:** In development · **Agreed:** Suggested, then approved

IP addresses change and are shared.

**Example:** Karim moves from Wi-Fi to mobile data, and his IP address changes. The app still knows it is the same phone, because its own ID stays.

**How to check:** Changing network keeps the same ID.

## REQ-111: English now, Bangla easy to add

**Status:** In development · **Agreed:** Decided

No text fixed inside the code.

**Example:** Today the app says "Pothole ahead, slow down". Next year someone adds a file with the Bangla text, and the whole app can speak Bangla.

**How to check:** Adding a second language file changes all text and voice.

## REQ-112: Choose your vehicle and driver or passenger

**Status:** In development · **Agreed:** Suggested, then approved

Bike, CNG, car, bus, truck, train or bicycle.

**Example:** Salma gets on a bus and picks "Bus" and "Passenger". Karim picks "Bike" and "Rider".

**How to check:** The choice is saved with each trip.

## REQ-113: Passengers can report while moving

**Status:** In development · **Agreed:** Suggested, then approved

Their hands are free. Riders and drivers can't.

**Example:** Salma sits in a moving bus and reports a hole she sees from the window. Karim's button stays off while his bike is moving.

**How to check:** The report button works in motion only in passenger mode.

## REQ-238: List of supported phones

**Status:** In development · **Agreed:** Suggested, then approved

The oldest Android and iPhone versions, and what happens if a sensor is missing.

**Example:** Jamal's old phone has no motion sensor. The app tells him that bump sensing is off, but warnings still work.

**How to check:** A phone below the limit gets a clear message. A phone with a missing sensor shows which features are off.

## REQ-239: Hot or full phone stops video first

**Status:** Ready to test · **Agreed:** Suggested, then approved

Warnings never stop for this reason. Works like REQ-079 for low battery.

**Example:** Karim's phone gets very hot at midday. Recording stops, but he still hears about the next hole.

**How to check:** On a hot phone and on a full phone, video stops and warnings continue.

## REQ-240: Test button for sound and vibration

**Status:** Ready to test · **Agreed:** Suggested, then approved

**Example:** Before leaving home, Nila presses Test. She hears the voice and feels the vibration, so she knows both work.

**How to check:** One press plays a sample warning before the ride.

## REQ-452: The best UI we can make

**Status:** Ready to test · **Agreed:** Decided

For the Android app, the iPhone app and the web admin dashboard. Suggested way: one design style everywhere, clear words, large buttons, light and dark colours, and as few taps as possible. It follows the rules for no touching while riding (REQ-122) and for people who see or hear less (REQ-255).

**Example:** Nila opens the app for the first time. She finds the ride button at once and books a bike without asking anyone. The screen looks clean, by day and at night.

**How to check:** Suggested way: at least five people who have never seen the app finish the main tasks without help. The owner looks at every main screen before it is called finished.
