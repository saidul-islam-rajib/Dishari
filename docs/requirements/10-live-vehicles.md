# Live vehicles

[All requirement areas](README.md)

## REQ-114: Show approaching buses, bikes, CNGs, trucks and trains

**Status:** Undeveloped · **Agreed:** Decided

Uses phones of people in those vehicles, including passengers. It can't be tested with only one user.

**Example:** Salma's bus is coming fast on Karim's road. Her phone shares this, and Karim hears "Bus reported nearby, be careful".

**How to check:** Two test phones in different vehicles produce the right warning.

## REQ-115: Check the vehicle type and merge passengers

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Compare speed and stops. Many phones in one bus count as one bus, and the label ends when someone gets off.

**Example:** Twenty passengers in one bus use the app. Karim's phone sees one bus, not twenty. When Salma gets off and walks, she stops counting as a bus.

**How to check:** Five phones in one bus appear as one bus.

## REQ-116: Warn only for real danger from vehicles

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Fast vehicle approaching or one stopped suddenly ahead. Never an exact distance, and never that the road or track is clear.

**Example:** Five buses move slowly around Karim in normal traffic, and he hears nothing. One bus ahead stops suddenly, and he is warned.

**How to check:** Normal traffic gives no live vehicle warnings.

## REQ-117: Share location without names and delete it soon

**Status:** Undeveloped · **Agreed:** Suggested, then approved

For live vehicles.

**Example:** Karim's phone knows a bus is near, but not that Salma is in it. Her position is deleted soon after.

**How to check:** Shared positions carry no name and are gone after the set time.

## REQ-421: Show bikes and other vehicles coming from the front and from behind

**Status:** Undeveloped · **Agreed:** Decided

Adds the direction to REQ-114, for bikes, cars, CNGs, buses, trucks and the others there. Works when a rider, driver or passenger in that vehicle uses our app. Suggested way: a short voice message such as "Bike from behind", and an arrow on the screen. Only when there is real danger, as in REQ-116. It needs internet, and it never says that the road is clear.

**Example:** Karim rides slowly near Place C. Nila comes fast from behind, and both use the app. Karim hears "Bike from behind" and stays in his line.

**How to check:** Two test phones, first on two bikes and then in other vehicles: the message gives the correct side, front or back, in at least 95 of 100 tries. Vehicles on another road give no message.

## REQ-494: See other active riders near you on the map

**Status:** Undeveloped · **Agreed:** Decided

While someone rides with the app, they can see other people nearby who are riding with the app at that moment. People who aren't riding are not shown. REQ-114 and REQ-421 give the danger warnings. This one is the view on the map. Suggested way: only a vehicle icon, its direction and a rough distance. No name, photo or phone number. An icon disappears as soon as that ride ends. The start and end of each ride are hidden, so nobody can find a home. No record is kept of who was near whom. People can switch off being seen, and the app says this clearly at the start. It needs internet, and an empty map never means that the road is clear.

**Example:** Karim rides to work and sees two bike icons and one CNG icon near him. One of them is Nila, but he can't see that. When she parks, her icon disappears.

**How to check:** Two test phones ride near each other, and each sees the other's icon. When one ride ends, its icon disappears within a few seconds. A phone with sharing switched off is never seen. No name or number is sent to the other phone.

## REQ-505: Ride together with friends

**Status:** Undeveloped · **Agreed:** New suggestion, not confirmed

Suggested by us, not decided. REALRIDER, EatSleepRIDE and REVER have this. A private group sees each other by name on the map, and only after each person agrees. It ends with the ride. A voice message tells the group if someone has stopped for long. Extends REQ-494.

**Example:** Karim and Nila ride out of the city with two friends. One friend stops for long, and the others hear it and wait.

**How to check:** Three test phones in a group see each other, and a fourth phone doesn't. When the ride ends, nobody sees the others.
