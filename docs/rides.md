# Step 6: rides

Step 6 ends with complete trips, booked, ridden, cancelled and rated by pretend people with pretend money (REQ-343). It follows the design in [Ride flows](architecture/ride-flows.md), [Changing and cancelling](architecture/cancelling.md) and [More features](architecture/more-features.md). One commit each, pushed ten at a time. Android and iPhone get each screen together.

Rider papers, licences and face checks belong to the service Identity, and money belongs to Payments. Both have their own plans.

## Defaults

| Topic | Default |
| --- | --- |
| Services | Three new ones. Rides holds services, areas, prices, trips, fines and ratings. Tracking holds live places in Redis for seconds, trip paths and share links. Talk holds chats, calls, notices and the inbox |
| Switched off | Rides are off for the public until Identity reports a valid licence (REQ-209, 363). A pretend mode, on only in test systems, lets test accounts ride |
| Vehicles | Bike first. CNG and car use the same rules with their own data (REQ-223, 224, 273). Which kinds are open is set for each area |
| Route and time | Through an adapter. Until there is a map key, a pretend map company measures the straight line and a road factor from the settings. The server gives the shortest way and one other way, and the phone counts the serious holes on both, because it already has the hole map (REQ-276) |
| Live connection | The phone sends its place with short requests, and receives changes over one open stream. When the stream breaks, the phone asks for the whole state again |
| Price | Base, distance, time, busy hour, tolls and extras, each on its own line, in paisa. The busy factor has a highest value that admins can't pass (REQ-267). A quote is frozen and valid for 5 minutes |
| Search | 60 seconds, 15 seconds for each offer, one rider at a time, within 3 km. "Keep looking" goes on for up to 15 minutes (REQ-516) |
| Trip code | 4 digits, shown to the customer, typed by the rider at the start. A code that is wrong 5 times is locked, and the customer gets a new one in the app, at most 3 times. After the start, a new code is shown for an early end (REQ-379) |
| Early end | The driven part of the road decides the price. Waiting is paid in full, and a customer who gets off by choice pays at least the start price. An accident or feeling unsafe needs no code, and a person looks at it (REQ-265) |
| A change of the trip | The customer asks for a price for the new way and sends its number. The rider has 2 minutes to answer. Without a yes, the old trip stays, or another rider gets the new way at once (REQ-263) |
| Cancelling | The app asks for the fine first and sends back the number of the answer it showed. That answer is good for 2 minutes, also when the free time ends or an admin changes the amount in between. Safety reasons and claims that the app can't check cost nothing and go to the team. A rider who comes later than 10 minutes after the expected time costs nobody anything (REQ-214, 537, 539 to 541) |
| Fines | A ride carries only the fines that were shown with its price. A fine that comes later waits for the next ride. Money off counts only as whole amounts that fit under the price. The company pays a rider's fine to the customer in advance twice a month, and never for the same two people again within 30 days (REQ-538, 542) |
| Questions about a fine | A person can ask for 30 days, and the team answers within 48 hours. Rides keeps the question and the answer, because the facts of the ride are there, so no message goes through Support (REQ-287) |
| Claims that the app can't check | The team decides. It can fine the other person or nobody, never the person who was told that the cancel is free (REQ-540, 541) |
| A pause | 5 cancels in 24 hours give a pause of 24 hours, and the fourth gives a warning. The person can't book or go online. The team can end it (REQ-543) |
| A customer who doesn't come | After 10 minutes the rider can leave, only when the live place shows them at the pickup. Until task 13 sends live places, this can't be used (REQ-264) |
| Late steps | A phone without internet keeps each step with its time and sends it later. The server never takes a time before the last step or after now (REQ-266) |
| Missing passenger | Built with cancelling and fines, in task 11, because it gives a fine |
| SMS to the other traveller | Sent by Talk, once Identity has told the plate of the rider (REQ-261) |
| Free time to cancel | 3 minutes after the accept, longer when the rider doesn't come nearer |
| Fine | Tk 20 for each fine score, at most Tk 100 open, with one fine for each accepted offer (REQ-538) |
| Distance left | Along the road, in metres below 1 km, from one calculation in Tracking, so both phones show the same number (REQ-372, 535) |
| Second place | After 50 m away from the pickup with good GPS. After 300 m the customer must confirm a new pickup |
| Rest | A notice after 8 hours online in a day, and no new offers after 12 (REQ-281) |
| Women riders | A wish of the customer, and a switch of the woman rider. Whoever hasn't shared this detail isn't offered, and nobody is asked for it (REQ-272, 504) |
| Calls | Through the app's own server, with only time and length saved. Until a call company is chosen, a pretend one connects the call and carries no sound. A call rings for 40 seconds, ends when one phone is silent for 45 seconds, and is possible until 24 hours after the ride. Whoever stopped the messages gets no calls either (REQ-366) |
| The customer's number | Off at first. When it is on, only the rider of the ride going on can read it, and only until the ride ends. A rider's number is never shown (REQ-478) |
| Chat | One chat for each customer and rider, with all their rides in it. During a ride it always works. After it, either side can stop messages for this person or for everyone, and the other only reads that the chat is closed. After 3 messages without an answer the sender waits (REQ-367, 368) |
| A chat and the team | Opened only with a case number and a reason, and each time is noted (REQ-365) |
| Unusual stop | A question to both after 10 minutes without moving, or 400 m off the road for 3 minutes. No answer from the customer in 2 minutes tells the team (REQ-392) |
| Notices | Every notice is sent within its own time and otherwise only kept in the inbox. It never holds a name, a place or the words of a message. Only offers can be switched off (REQ-254, 458) |
| Ride on the lock screen | The server sends only the step and the time of arrival. The number plate and the trip code are put there by the phone itself and never go through Apple or Google. The minutes count down on the phone, and a new time is sent when it moves by a minute (REQ-508) |
| Sending notices | A pretend company until there are accounts at Apple and Google |
| Ratings | One to five stars within 7 days of the ride. A rating stays hidden until both have rated or the days are over, so nobody rates in revenge. Three stars or fewer ask for a reason. Traffic, weather, roads and the app's own faults never lower an average (REQ-369) |
| Average | Shown from 5 ratings on, with one decimal. Until then the person is new, so a single rating can't be guessed. The person never sees who gave which stars (REQ-370) |
| A fair check | Safety reasons, two low ratings for the same ride, and a low rating with an average below 4.0 go to the team. The second of two low ratings waits until the team has decided. No rating blocks anybody by itself, and nobody decides about their own ride (REQ-217) |
| Complaint about a ride | The person chooses what is wrong and sends it. The booked places, the real end, the times and the price come from Rides when the member in charge opens it, so nothing is copied. If Rides can't answer, the complaint is still taken (REQ-345, 213) |
| Danger first | Harassment, violence, theft, drunkenness, careless riding, no helmet or another person: answered within the short limit, not stopped by the daily limit, and the two people never meet again by booking. Blocking an account stays a person's decision (REQ-334, 270, 271) |
| Second look | Once for each complaint, by a member who didn't decide the first time. Nobody answers about their own ride (REQ-335) |
| Safety line | Open during a ride and 30 minutes after it, for its two people only. It is a number the team sets. While there is none, the app offers a call back, which is answered within the short limit. If Rides can't answer, the line counts as open (REQ-392) |
| Question after a ride | "Did you feel safe?" stands on the rating page. A no is a serious complaint about that ride, so it reaches the team at once and keeps the two people apart (REQ-393) |
| Film by the rider | The server tells the customer first, and only then may the phone start. It counts for that rider and that ride only (REQ-500) |
| Trip video | Stays locked on the rider's phone and leaves by itself after 7 days (REQ-500) |
| Bike tracker | Built last with a pretend tracker, and off for the public |

Every number is a setting.

## Tasks

| # | Task | Requirements | Corner cases in the tests | Done when |
| --- | --- | --- | --- | --- |
| 1 | This plan | REQ-193 to 195 | | The plan names every requirement of step 6 |
| 2 | The service Rides with its own database user, network, addresses and rights | REQ-424, 532 | Stranger, customer and team member without the right | It starts with one command and passes the attack tests |
| 3 | Services and areas: which vehicle, where, when, off by a licence or in danger | REQ-209, 224, 253, 273, 337, 338, 363 | Border of an area, midnight, licence ends during a trip | A closed service says why, and a running trip goes on |
| 4 | Distance and time through an adapter, with a motorbike route where there is one | REQ-276, 495 | No route, no answer, route over a serious hole | A pretend company answers the same way every time |
| 5 | Prices and frozen quotes | REQ-212, 267, 268, 381, 464, 517 | Rounding, busy hour begins between quote and booking, expired quote, highest factor | The parts always add up to the total |
| 6 | Riders online and offline, and their choice of work | REQ-279, 281, 398, 484, 503 | Papers end while online, two phones, long hours | Only riders who may ride are found |
| 7 | Booking with stops and wishes, for oneself or another person | REQ-211, 261, 263, 378, 515 | Same booking sent twice, second open trip, pickup outside the area | One booking makes one trip |
| 8 | Finding a rider, with a chosen rider, "never again" and women riders | REQ-259, 260, 272, 371, 472, 476, 504, 516 | Two accepts at once, silence, nobody online, moving bike | Exactly one rider gets the trip |
| 9 | Life of a trip: arrive, code, start, finish, early end, another rider | REQ-230, 264 to 266, 344, 357, 379, 473 | Lost connection, wrong code, repeated message, closed trip | Phone and server agree after every break |
| 10 | Changing the pickup, destination or stops | REQ-263, 535 | No answer, rider refuses, price goes down, change during the ride | Price and directions change together, or not at all |
| 11 | Cancelling with free time and fault | REQ-214, 537, 539 to 541 | One second before and after, both at once, cancel and start at once | What was shown is what counts |
| 12 | Fines, their life, questions and a pause after many cancels | REQ-287, 538, 542, 543 | Two rides at once, cancelled ride, removed fine, highest total | A fine is taken once |
| 13 | The service Tracking with live places of both sides | REQ-372, 535 | Old rider, stranger's trip, late places, GPS jump, no permission | Only the two people of a trip see each other |
| 14 | Meeting at the pickup: distance left, arrival, second place, standing or wrong way | REQ-372, 535 | Walking to the pickup, jump under a flyover, no signal | Both phones show the same number |
| 15 | Trip paths, share links and night trips | REQ-202, 221, 362 | Link after the end, guessed link, taken back | A link ends with the trip |
| 16 | Unusual stop or route, and the short question to both | REQ-216, 392 | Traffic jam, tunnel, answered late | The team hears of it when nobody answers |
| 17 | The service Talk with chat that stays, quick messages and stopping | REQ-364, 365, 367, 368, 419, 420 | Blocked, sent offline, sent twice, read during a ride | Both see the same history |
| 18 | Calls without numbers, and the customer's switch to show theirs | REQ-269, 366, 477, 478 | Call after the trip, hidden number, no answer | No number reaches the other phone by itself |
| 19 | Notices, inbox and the trip on the lock screen | REQ-254, 458, 508 | Notices off, late notice, ended trip | Trip messages and adverts are apart |
| 20 | Ratings both ways, with reasons, praise and a fair check | REQ-217, 369, 370, 371 | Late, twice, revenge after a complaint | A low rating alone blocks nobody |
| 21 | Phones: places, search and price before booking | REQ-220, 252, 455, 461, 466 | Offline, no permission, place without a name | A ride is booked in a few taps |
| 22 | Phones: searching, rider on the way, second place, distance left | REQ-357, 372, 476, 516, 535 | Lost signal, new rider, late rider | The last place is never shown as live |
| 23 | Phones: trip, share, help, code, end and rating | REQ-202, 216, 274, 369, 379 | App killed, phone changed, no internet | Hole warnings go on during the trip |
| 24 | Phones: change, cancel and fine pages | REQ-263, 537 to 543 | Free time ends while reading | The amount is seen before the cancel |
| 25 | Phones: rider mode, online, offers and work choice | REQ-249, 260, 279, 484, 503 | Offer while moving, offer gone | Nothing has to be touched while riding |
| 26 | Phones: rider to the pickup and during the trip | REQ-264, 507, 535, 536 | Customer moves, missing customer | The voice leads to the right place |
| 27 | Phones: chat and calls | REQ-364 to 368, 477, 478 | Read aloud while riding, large text | Both sides can write and stop |
| 28 | Phones: history, receipts and monthly numbers | REQ-274, 275, 284, 465, 480 | Refund, month border, hidden exact address | A month is the sum of its receipts |
| 29 | Dashboard: services, areas and prices | REQ-101, 102, 253, 267, 337, 338 | Undo, two people at once | A price can be tried before it counts |
| 30 | Dashboard: live trips, one trip and its history | REQ-221, 336 | Many trips, no right to see places | Opening a trip is recorded |
| 31 | Dashboard: fines, cancels, ratings and pauses | REQ-217, 287, 543 | Own case, decided twice | A second person decides a question |
| 32 | Complaints and lost things from the trip itself | REQ-213, 219, 270, 271, 333 to 335, 345 | Old trip, both complain, danger first | A complaint carries its trip |
| 33 | Safety: question after the trip, line during it, and the rider's film | REQ-392, 393, 500 | Full phone, film without the notice | A film leaves the phone only with a report |
| 34 | Riding style and service reminder, on the phone only | REQ-502, 520 | New phone, no GPS | No service has a field for them |
| 35 | Trips for later, reminders and the airport line | REQ-262, 380, 472, 474, 518 | Clock change, rider cancels before, return used twice | A planned trip looks for its rider in time |
| 36 | Share, split and other trips with a car | REQ-223, 373 to 377, 383, 456 | One person leaves, own fare too low | Each kind is data, and off at first |
| 37 | Rain, fuel, parking and repair on the way, and new dangers for bikes | REQ-495, 506, 511 | No data, moving bike | The app never says that the road is safe |
| 38 | Busy places, busy hours and owners with several vehicles | REQ-396, 399 | Few trips, one rider alone | No place of a single person can be read from it |
| 39 | Account page, look, contact ways and the closing of an account with an open trip | REQ-256, 459, 463, 469, 470 | Dark look in sunlight, open fine | Every page follows the look |
| 40 | Booking by phone call and by message | REQ-384, 509 | Unknown number, two bookings | The same checks as in the app |
| 41 | The service that reads bike trackers, with a pretend tracker | REQ-521 to 523, 526 | Unknown device, wrong password, repeated data | A signal reaches only its owner |
| 42 | Parked bike: alert at the first movement, silence and theft | REQ-524, 525, 527, 528 | GPS jump alone, dead battery, bumped by a person | An alert rings at once, and a GPS mistake never starts one |
| 43 | Phones and dashboard: find my bike | REQ-521 to 528 | No signal, shared with family | It says "last seen" when it isn't live |
| 44 | Maps of the districts and thanas a rider has visited, and of where they ride most | The owner's wish of 30 December | Wrong GPS point at a border, one ride from phone and tracker, history deleted | Only the rider sees them, and each ride counts once |
| 45 | Metro, bus and traffic information | REQ-382, 462 | No data | Missing data is said openly |
| 46 | A hundred pretend riders and customers for a whole day | REQ-342, 343 | Restarts, lost messages, everybody at once | Every trip ends in a right state, and no fine or price is counted twice |
| 47 | Check of every requirement of this step | all of the above | | Each one names its tests |

## Later steps

| Left out here | Where |
| --- | --- |
| Packages, discounts, points, tips, payouts and everything that moves money (REQ-215, 257, 282, 285, 286, 331, 332, 339, 387, 397, 401, 434, 444, 450, 471, 482, 483, 510, 519) | Step 7 |
| Other people on the road, and riding with friends (REQ-114 to 117, 421, 494, 505) | Step 8 |
| The app on a car screen, booking by voice or calendar, family and company accounts, invitations, gift cards, partners and the helper (REQ-218, 258, 385, 386, 388, 390, 391, 457, 512) | Steps 7 and 8 |
| Signing in with another company's account, and the public status page (REQ-351, 460) | Step 9, because both need a public address |
| Rider papers, face, helmet and the safety lesson (REQ-210, 277, 278, 280, 346, 497) | The plan of Identity |
| Sound recording and reports by voice (REQ-496, 499) | After the law check |
