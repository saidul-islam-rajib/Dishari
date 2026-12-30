# Running the services

[All requirement areas](README.md)

## REQ-336: Live screen of all trips and orders

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Shows what is stuck, late or in danger, by area and service.

**Example:** Sadia sees an order that hasn't moved for 20 minutes. She calls Jamal before Salma complains.

**How to check:** A stopped test trip appears on the screen within the set time.

## REQ-337: Admin controls each service by area

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Switch on or off, prices, fees, hours, distance and vehicle types. Uses the safe limits in REQ-102.

**Example:** Admin opens food in one area first. People in other areas see "Coming later".

**How to check:** A change in one area doesn't touch another area.

## REQ-338: Pause services in a dangerous area

**Status:** Undeveloped · **Agreed:** Suggested, then approved

For floods, strikes, storms or violence. Trips already started get help to finish safely.

**Example:** A road is under deep water. Rafi pauses bikes there, and Jamal gets a safer way out.

**How to check:** No new trip starts in a paused area, and open trips stay visible.

## REQ-339: Two people for large refunds and payments

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The amount is set by admin. No one can approve their own request.

**Example:** Rafi wants to refund Tk 5,000. Sadia must also say yes before the money goes.

**How to check:** A large test refund stays waiting until a second person agrees.

## REQ-340: Find false trips, orders and locations

**Status:** In development · **Agreed:** Suggested, then approved

False GPS, riders and passengers working together, false delivery and false refunds. A person checks before a penalty.

**Example:** An account finishes 30 trips without moving. The app marks it, and Sadia looks before any payment.

**How to check:** Planted false trips are found, and honest test trips aren't blocked.

## REQ-341: Keep business records apart from videos

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The 2021 digital commerce rules say 6 years for business records. Video still follows its own deletion time in REQ-120.

**Example:** Salma deletes her account. The app says which payment records the law keeps, and deletes the rest.

**How to check:** Deleting a user's video doesn't delete the legal payment record, and the user is told what is kept.

## REQ-342: Works when very many people use it

**Status:** Undeveloped · **Agreed:** Suggested, then approved

A target number of users, trips and orders is chosen in planning. Danger warnings always come first.

**Example:** It rains on the evening before Eid, and everyone books at once. Booking gets slower, but Karim's warning comes on time.

**How to check:** At the target load, booking still works and warnings aren't slower.

## REQ-343: Test every service with pretend people and money

**Status:** In development · **Agreed:** Suggested, then approved

The owner is the only real user at first, so other roles are played by test accounts.

**Example:** The tester agent plays Salma and Jamal. It books a ride, finishes it, pays with pretend money and gets a refund.

**How to check:** One test runs a full ride, payment and refund without real money. Each later service gets the same kind of test before it opens.

## REQ-351: Public status page

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Shows which services work, what is broken and when the next news comes. It runs apart from the main system.

**Example:** Food ordering stops. Mitu opens the page and sees "Food is down, next update 2:30 pm".

**How to check:** The page works when the main system is off.

## REQ-363: Each service stays off until its licence is saved

**Status:** Ready to test · **Agreed:** Suggested, then approved

REQ-209 does this for rides. This one does it for courier, wallet, restaurants and shop. The owner gets the licences.

**Example:** The courier licence isn't ready. Parcels stay switched off while rides work.

**How to check:** A service without a valid saved licence can't be switched on.

## REQ-418: Hotel booking

**Status:** Later · **Agreed:** Decided

Uber sells this in some countries. The owner finds the partner.

**Example:** Salma goes to Cumilla for two days. She books the car and the room in the same app.

**How to check:** A test booking and a cancel both match the hotel's own record.

## REQ-433: Map service that other businesses can use

**Status:** Later · **Agreed:** Decided

Like Pathao Maps. Other companies connect to it to get four things: address suggestions while typing, routes with several stops, an address from a map pin, and distance and arrival time to many places. Suggested way: use our own places and OpenStreetMap data, because Google's terms may not allow selling its results (see REQ-431).

**Example:** A flower shop connects its website to our map service. When a customer types "Place D", the right addresses appear.

**How to check:** A test company with its own key gets a correct answer for all four. Without a key, it gets nothing.
