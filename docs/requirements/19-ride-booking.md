# Ride booking

[All requirement areas](README.md)

## REQ-209: Government approval before any paid ride

**Status:** Ready to test · **Agreed:** Decided

Suggested way: A BRTA certificate for the company and for each vehicle. The policy was under review in December 2026, so check it again before building. The owner gets the licence. Agents build the switch that keeps booking off until it is saved.

**Example:** The app is ready, but the certificate is not. Booking stays switched off until it arrives.

**How to check:** Booking can't be switched on without a valid saved certificate.

## REQ-210: Check riders and vehicles

**Status:** Ready to test · **Agreed:** Decided

Suggested way: National ID, driving licence, registration, tax token, certificate, matching photo and expiry dates.

**Example:** Jamal's licence expires on Sunday. On Monday he gets no trips until he adds the new one.

**How to check:** An expired document stops new trips.

## REQ-211: Book a bike ride

**Status:** Undeveloped · **Agreed:** Decided

Suggested way: Pickup, destination, price before booking, nearest rider, live arrival and cancel.

**Example:** Salma books a ride from Place B. She sees the price and when Jamal will arrive before she confirms.

**How to check:** A test trip works from request to receipt.

## REQ-212: One clear price

**Status:** Undeveloped · **Agreed:** Decided

Suggested way: The same price for passenger and rider, with the discount, our fee and the rider's earning shown. Follows BRTA's price rules, reported in May 2026 as no bidding and a fee of 15% at most. The booking page also shows the arrival time, and the old price crossed out when there is a real discount, as Uber does.

**Example:** Salma has a discount. Jamal sees it before he accepts, so they don't argue at the end.

**How to check:** Both screens and the receipt show the same price, and nothing such as pickup, insurance or VAT is added after booking.

## REQ-213: Report demands for extra money and trips outside the app

**Status:** Undeveloped · **Agreed:** Decided

Pathao has this.

**Example:** A rider asks for Tk 100 more. Salma reports it with one tap after the trip.

**How to check:** The report carries the trip and price record.

## REQ-214: Fair accepting and cancelling

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The rider sees the pickup area, destination area and pay before accepting. Only the person who caused a cancellation can be charged. The amounts and rules are in REQ-538 to 543.

**Example:** Jamal cancels the trip, so Salma pays nothing.

**How to check:** When a rider cancels without a reason, the passenger is never charged. When the passenger doesn't come, REQ-264 decides.

## REQ-215: Payments

**Status:** In development · **Agreed:** Decided

Suggested way: Cash, bKash or similar, cards, tips, refunds and paying the riders, through a licensed payment company. The owner finds the payment company. Agents make the app ready to connect to it.

**Example:** A payment fails after a trip and Salma tries again. She is charged only once.

**How to check:** The same payment sent twice is charged once.

## REQ-216: Passenger safety

**Status:** In development · **Agreed:** Decided

Suggested way: Match the rider and number plate, a trip code, trip sharing, a check on unusual stops or routes, a 999 button, and helmets for two.

**Example:** The bike stops for ten minutes on a strange road. The app asks Salma if she is okay.

**How to check:** A simulated long stop starts the check.

## REQ-217: Ratings from both sides, checked fairly

**Status:** Undeveloped · **Agreed:** Decided

Suggested way: A low rating alone never blocks anyone.

**Example:** Jamal gets one angry rating. Sadia looks at the trip before anything happens to his account.

**How to check:** No account is blocked for ratings without a person checking it.

## REQ-218: Accident cover for rider and passenger

**Status:** Undeveloped · **Agreed:** Decided

Suggested way: Through a licensed insurance company, with written limits and steps to claim. The owner finds the insurance company. Agents make the app ready to connect to it.

**Example:** Salma is hurt on a trip. She sees what is covered and how to claim.

**How to check:** The cover can be read before booking.

## REQ-219: Trip help and lost items

**Status:** Undeveloped · **Agreed:** Decided

Uber has this.

**Example:** Salma leaves her bag on a trip. She contacts Jamal in the app without either of them seeing the other's number.

**How to check:** Phone numbers stay hidden from both people, unless the customer has turned theirs on (REQ-478).

## REQ-220: Exact pickup point

**Status:** Undeveloped · **Agreed:** Decided

Suggested pickup places, the correct side of the road and a landmark note. Pathao and Uber have this.

**Example:** Salma stands on the west side of the road. Jamal comes to that side, so nobody has to cross.

**How to check:** The pickup error is measured at five test places.

## REQ-221: Records and complaints for the government

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Keep what BRTA asks for, such as trips, prices, tracking and VAT records.

**Example:** BRTA asks for last year's trips. The team exports them in one file.

**How to check:** The exported file matches the trip records.

## REQ-259: How a request finds a rider

**Status:** Undeveloped · **Agreed:** Decided

Offered to suitable riders nearby, then to the next ones if nobody answers. The waiting time is configurable. The passenger is told if nobody is found. Pathao and Uber have this.

**Example:** Two riders don't answer, so the request goes to Jamal. Salma sees one screen that says "Finding a rider".

**How to check:** With no riders online, the passenger gets a clear message within the set time.

## REQ-260: Riders accept requests only when stopped

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Keeps REQ-122: no touching the phone while riding.

**Example:** Karim is riding when a request comes nearby. The app waits, or gives it to a rider who has stopped.

**How to check:** While the bike moves, no new request asks for a touch. It is shown after the bike stops.

## REQ-261: Book for another person

**Status:** Undeveloped · **Agreed:** Decided

The passenger's name and number are added, and they get the rider's details by SMS. Uber has this.

**Example:** Salma books a CNG for her father. He gets an SMS with the driver's name and number plate.

**How to check:** The person travelling gets the trip details without having the app.

## REQ-262: Book a ride for later

**Status:** Undeveloped · **Agreed:** Decided

If no rider is found in time, the passenger is told early. Uber has this.

**Example:** Salma has an exam at 9 am. She books the evening before, and is told at 8 am that Jamal will come.

**How to check:** A booking for tomorrow is offered at the set time, and a failure is reported before the pickup time.

## REQ-263: Add a stop, or change the pickup place or destination

**Status:** Undeveloped · **Agreed:** Decided

The customer can change the pickup place or the destination after the rider has accepted, and can add a stop. The new kilometres and the new price are shown, and both people must agree before it changes. Uber has this. Suggested way: a change is not a cancel, so it gives no fine score. If the trip becomes much longer and the rider says no, another rider is found and nobody is fined.

**Example:** On the way home Salma needs medicine. She adds a stop, sees Tk 30 more, and Jamal accepts.

**How to check:** The price and kilometres change only after both accept. A rider who refuses a much longer trip gets no fine score, and neither does the passenger.

## REQ-264: Waiting time and a missing passenger

**Status:** Undeveloped · **Agreed:** Decided

Free waiting minutes, then a shown charge. After a set time the rider can leave. Uber and Grab have this. Suggested way: when the passenger doesn't come, it counts as the passenger's cancel and gives one fine score. The passenger is warned while the rider waits. The rider must really be at the pickup place.

**Example:** Jamal waits ten minutes and calls twice. Salma doesn't come, so he can leave and is paid for his time.

**How to check:** A no-show follows the set times, and the rider's place at the pickup is recorded. A rider who isn't at the pickup place can't report a no-show.

## REQ-265: A trip that can't be finished

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Breakdown, accident, sickness or a closed road. A fair part of the price, and help finding another ride.

**Example:** Jamal gets a flat tyre halfway. Salma pays only for the part travelled, and the app finds her another rider.

**How to check:** A stopped test trip charges only by the set rule and offers a new ride.

## REQ-266: A trip or order survives lost internet or a server problem

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The state is saved on the phone and the server, and matched again later.

**Example:** Jamal's phone loses internet on the way. The trip continues, and the price is correct when he is online again.

**How to check:** Internet is cut during a test trip. The trip ends with one correct price and one record.

## REQ-267: Limit on higher prices at busy times

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The higher price and the reason are shown before booking. Admin sets the highest limit, within the government rules.

**Example:** It rains and many people want rides. Salma sees that the price is higher before she decides.

**How to check:** In a test rush, the price never passes the limit.

## REQ-268: Tolls, parking and other extras are shown

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Before the trip when known, and as separate lines on the receipt.

**Example:** Salma's car crosses a toll bridge. The toll is on a separate line, so she knows why the total is higher.

**How to check:** No line appears on the receipt that wasn't shown or agreed.

## REQ-269: Messages and calls without showing phone numbers

**Status:** Undeveloped · **Agreed:** Decided

Between passenger, rider, courier and receiver. The customer can choose to show their number to riders, see REQ-478. Both people keep the full history, see REQ-365. After the trip, the choice in REQ-419 decides if new messages can be sent. Uber has this.

**Example:** Jamal can't find the gate. He calls Salma through the app, and later nobody has the other's number.

**How to check:** Neither person can see the other's number, during or after the trip, unless the customer has turned theirs on (REQ-478).

## REQ-270: Report unsafe riding or a missing helmet

**Status:** Undeveloped · **Agreed:** Decided

During the trip with one tap, or afterwards. Pathao has helmet reports.

**Example:** Jamal rides too fast. Salma taps "Unsafe riding", and Sadia calls after checking the speed record.

**How to check:** A report reaches the safety team with the trip details.

## REQ-271: Passengers can also be reported

**Status:** Undeveloped · **Agreed:** Suggested, then approved

For not paying, threats, drunkenness or harassment. Riders need protection too.

**Example:** A passenger refuses to pay and shouts at Jamal. He reports it, and Rafi looks at the trip.

**How to check:** A rider's report gets the same steps and review as a passenger's.

## REQ-272: Women can ask for a woman rider

**Status:** Undeveloped · **Agreed:** Decided

Offered when one is nearby, without promising it. Nobody is forced to share private details. Uber has this.

**Example:** Salma is going home late and asks for a woman rider. Nila is nearby and accepts.

**How to check:** With no woman rider nearby, the app says so and lets the passenger choose.

## REQ-273: Each vehicle type has its own rules

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Seats, luggage, documents, price and safety steps for bike, car and CNG. Bikes carry one passenger.

**Example:** Salma has two children and a suitcase. The app shows cars and CNGs, but no bikes.

**How to check:** A booking for three people isn't offered to a bike.

## REQ-274: Trip history and receipts

**Status:** Undeveloped · **Agreed:** Decided

Both riders and customers can open every past ride. The customer sees the amount, the start, the end, the total kilometres, how long it took, the date, the price parts and the rider. Pathao and Uber have this. What the rider sees of the address follows REQ-275.

**Example:** Salma's office asks for proof of travel. She opens last week's trip and sends the receipt.

**How to check:** Every finished trip has a receipt that matches the payment. The start, end, kilometres and time of a test ride match what really happened.

## REQ-275: Hide exact addresses after a trip

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The rider's trip history shows only the area afterwards. An address that someone wrote in the chat stays in the chat, because the full chat is kept. Location records are kept only as long as the law or a complaint needs.

**Example:** Jamal took Salma home yesterday. Today his history shows only "Place B".

**How to check:** One day after a trip, the rider can't open the exact home address.

## REQ-276: Choose a smoother road

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The route shows known serious holes, and offers a safer way with the extra time.

**Example:** The short way has six deep holes. Karim sees another way that takes three minutes more, and takes it.

**How to check:** With a serious hole on the short route, a longer safe route is offered.

## REQ-344: A paid trip can't become a bill later

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Both people confirm that cash was received. A closed trip can't be charged again without a person's check and proof. Uber customers in Dhaka reported bills for cash trips months later.

**Example:** Salma pays Jamal Tk 409 in cash. Five months later no bill appears, because the trip was closed as paid.

**How to check:** A try to reopen a paid trip's bill goes to staff and never reaches the customer.

## REQ-357: Change the rider without starting again

**Status:** Undeveloped · **Agreed:** Suggested, then approved

If the first rider doesn't move, the passenger can ask for another at the same price. A booking can be passed on only a few times.

**Example:** Jamal's bike hasn't moved for five minutes. Salma taps "Another rider" and keeps her price.

**How to check:** The price stays the same. After the limit, the passenger can cancel for free.

## REQ-362: Offer to share every night trip

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The app asks once, and the user chooses the people and the hours. Extends REQ-202. Suggested way: people can also choose to share every ride, not only at night, as Cabify has.

**Example:** Nila turns it on. After 9 pm, her sister gets the trip link without Nila doing anything.

**How to check:** A night trip is shared only for users who said yes.

## REQ-372: Follow the rider live on the map

**Status:** Undeveloped · **Agreed:** Decided

From the accept until the end of the trip, the passenger sees where the rider is now, with the arrival time, name, photo, number plate, vehicle and rating. The app also says what the rider is doing. Suggested way: "Coming to you", "Almost there", "Arrived" and "On the trip". When the rider's phone has no internet, the last place shows with its time, not as live. For what the rider sees, see REQ-535. The distance left to the pickup place always shows, in kilometres or metres. Suggested way: the passenger sees the same number as the rider.

**Example:** Salma sees Jamal two minutes away. She goes down, checks the number plate and gets on.

**How to check:** The map, the arrival time and the words such as "Coming to you" and "Arrived" stay correct during a test trip. With the rider's internet off, the passenger sees how old the place is. The distance left is always visible, and both phones show the same number.

## REQ-373: Split the price with friends

**Status:** Undeveloped · **Agreed:** Decided

Like Uber. Each friend must accept the share first.

**Example:** Salma and two friends take a car. Each accepts one third, and the app takes three payments.

**How to check:** The shares add up to the full price, and nobody pays without accepting.

## REQ-374: Share a car with others going the same way

**Status:** Undeveloped · **Agreed:** Decided

Like Uber Share, for a lower price. Suggested way: only cars, never bikes, and people choose it themselves.

**Example:** Salma and a stranger both go to Place D. They share one car, and both pay less.

**How to check:** Two test passengers on the same road share a car, and each sees a lower price first.

## REQ-375: Trips to other cities

**Status:** Undeveloped · **Agreed:** Decided

Pathao cars and Uber have this. Road warnings stay in Dhaka, see REQ-066.

**Example:** Salma's family goes to Cumilla for a wedding. She books a car and sees the whole price first.

**How to check:** A test trip to another city shows the full price, with the return cost if there is one.

## REQ-376: Different car levels

**Status:** Undeveloped · **Agreed:** Decided

Pathao has Lite, Plus, Prime and Max. Uber also has large and electric cars.

**Example:** Salma is alone and takes the cheapest car. For her family of six she chooses a large one.

**How to check:** Each level shows its price, seats and what is different.

## REQ-377: Cars for special needs

**Status:** Undeveloped · **Agreed:** Decided

Uber has choices for wheelchairs, child seats, pets and easy entry. Shown only where such cars exist.

**Example:** Salma's grandmother uses a wheelchair. Salma chooses that kind of car, and the driver helps.

**How to check:** A request for a wheelchair car goes only to such cars.

## REQ-378: Tell the rider what you prefer

**Status:** Undeveloped · **Agreed:** Decided

Such as a quiet trip, or how to be told on arrival: a call, a message or waiting at the gate. Uber also lets people choose how the rider can find them at the pickup.

**Example:** Salma has a headache and chooses "Quiet trip". Jamal doesn't talk on the way.

**How to check:** The choice is shown to the rider before the pickup.

## REQ-379: A trip that ends early needs a code

**Status:** Undeveloped · **Agreed:** Decided

Pathao asks for a code when a trip is ended before the destination. The passenger also gets a reminder when the trip starts.

**Example:** A rider wants to stop halfway and end the trip. Salma doesn't give the code, and he must continue or call support.

**How to check:** A test trip can't be ended early without the passenger's code or a safety reason.

## REQ-380: Airport pickup

**Status:** Undeveloped · **Agreed:** Decided

Meeting place, waiting line for drivers and expected wait, like Uber.

**Example:** Salma lands in Dhaka. The app shows which gate to use, and the first driver in the line gets her trip.

**How to check:** Drivers in the airport area get trips in the order of the line.

## REQ-381: Faster pickup for a higher price

**Status:** Undeveloped · **Agreed:** Decided

Like Uber Priority. It finds a nearer rider. It never asks anyone to ride faster.

**Example:** Salma is late for an exam. She pays a little more and gets the nearest rider.

**How to check:** The faster choice gives an earlier pickup, with the same safe travel time.

## REQ-382: Metro and bus information

**Status:** Undeveloped · **Agreed:** Decided

Uber shows public transport in some cities. Suggested way: metro times and stations first.

**Example:** The road is full in the evening. The app shows that the metro is 20 minutes faster, and Jamal takes Salma to the station.

**How to check:** The app shows the metro beside a ride, with time and price.

## REQ-383: Bus or van for a large group

**Status:** Undeveloped · **Agreed:** Decided

Like Uber Charter.

**Example:** Salma's office takes 30 people to a picnic. She asks for a bus in the app and gets one price.

**How to check:** A test group request gets a price for the right size of vehicle.

## REQ-384: Book by phone call

**Status:** Undeveloped · **Agreed:** Decided

For people without the app. Uber does this for older people, and Pathao takes rental bookings by phone.

**Example:** Salma's grandfather has a simple phone. He calls, and Rafi books a CNG for him.

**How to check:** A booking made by staff on the phone works like one from the app.

## REQ-455: Report a place that is missing from the search

**Status:** Undeveloped · **Agreed:** Decided

Pathao's app has a "Missing Place" button. Suggested way: the person puts a pin on the map and writes the name. The team checks it, as in REQ-207, and then everyone can find it.

**Example:** Nila searches for a new clinic and can't find it. She taps "Place not found", puts a pin on it and writes the name. Rafi approves it, and the next person finds the clinic.

**How to check:** A missing test place is reported, approved and then found in the search.

## REQ-456: Offer your own fare for a CNG or car

**Status:** Undeveloped · **Agreed:** Decided

Pathao's app shows "Offer your fare" for CNG and cars, not for bikes. News reports from May 2026 say the government banned fare bidding on rides. So it is built with a switch and stays off until the rule allows it. While it is off, REQ-212 (one clear price) applies. REQ-416 is the same idea for rentals.

**Example:** The rule changes one day, so admin switches this on. Salma offers Tk 280 for a CNG that costs about Tk 305. A driver accepts, and that is the final price.

**How to check:** With the switch off, nobody sees it. With the switch on in a test, a driver accepts an offer, and the price can't change after that.

## REQ-461: Recent places, your own address text, or a point on the map

**Status:** Undeveloped · **Agreed:** Decided

Pathao's app offers all three when someone chooses a place. Extends REQ-252, saved places. A recent place can be removed from the list.

**Example:** Salma goes to the same office every day, so it is first in her recent places. For a friend's house without a number, she puts the pin on the map.

**How to check:** A test trip can be booked in each of the three ways, and a removed place doesn't come back by itself.

## REQ-462: Show traffic on the ride map

**Status:** Undeveloped · **Agreed:** Decided

Pathao's ride map has a traffic light button. We read it as a button that shows traffic. Suggested way: the traffic comes from the map company that admin has chosen, see REQ-431.

**Example:** Salma sees that the main road is red. She leaves ten minutes earlier.

**How to check:** One tap shows or hides the traffic colours, and the booking stays as it was.

## REQ-464: Cheaper bike ride for a longer wait

**Status:** Undeveloped · **Agreed:** Decided

Uber calls it Bike Saver. The lower price and the expected wait are both shown before booking. Suggested way: the rider sees the lower price too, before accepting.

**Example:** Karim is not in a hurry. He picks the cheaper bike, waits a few minutes more and pays less.

**How to check:** Both choices are shown side by side, and the cheaper one never hides its wait.

## REQ-465: Filter past trips and book one again

**Status:** Undeveloped · **Agreed:** Decided

Uber filters by account, date and service, and has a "Rebook" button. Extends REQ-274.

**Example:** Salma goes to her aunt every month. She opens last month's trip, taps "Book again" and sees today's price.

**How to check:** A test user finds a trip from last month with the filters and books it again in two taps. The new price is shown first.

## REQ-471: Automatic tip

**Status:** Undeveloped · **Agreed:** Decided

Uber lets people set a tip for every ride. Suggested way: it is off until the person sets it, the amount is shown before payment, and it can be changed or removed after each trip.

**Example:** Salma sets a tip of Tk 10 for every ride. After one bad trip she removes it before paying.

**How to check:** A tip is never added unless the person set it, and the receipt shows it on its own line.

## REQ-472: Choose how riders are matched for a booked-ahead ride

**Status:** Undeveloped · **Agreed:** Decided

Uber has this under Reserve. Extends REQ-262. Suggested way: any rider, a favourite rider first, or only riders with a high rating. The app says if a choice makes finding a rider harder.

**Example:** Nila has an early flight. She chooses a rider with a high rating the evening before.

**How to check:** Each choice changes which test riders get the request.

## REQ-473: Find another rider by itself if yours will be late

**Status:** Undeveloped · **Agreed:** Decided

Uber calls it Auto rematch, and people choose how it works. Suggested way: the same price or lower, with one message. The first rider isn't charged if the delay was not their fault. Extends REQ-357.

**Example:** Jamal is stuck behind a closed road. The app finds Salma another rider who is closer, and tells both of them.

**How to check:** In a test, a late rider is replaced only when the passenger has switched this on, and the price doesn't go up.

## REQ-474: Reminder to book at the right time

**Status:** Undeveloped · **Agreed:** Decided

Uber calls it Commute alerts. Suggested way: the person sets the days, the place and the arrival time. The app uses the traffic to say when to book.

**Example:** Salma must be at work at 9. At 8:05 the app says, "Book now to arrive on time".

**How to check:** The reminder comes early enough for a test trip to arrive on time.

## REQ-476: See a rider's profile and ask for that rider

**Status:** In development · **Agreed:** Decided

The customer sees the rider's profile: rating details, total kilometres ridden and more, and can ask for this rider. Suggested way: also photo, first name, vehicle, number of trips, time with us and praise. Never the home address, phone number or papers. If the rider is busy, far away or says no, the app offers another one. Extends REQ-370 and REQ-372.

**Example:** Salma had a safe trip with Jamal last week. She opens his profile, sees 4.9 stars and 12,400 km, and asks for him again. He is free, so he accepts.

**How to check:** A test customer opens a profile, sees the right rating and kilometres, and sends a request to that rider only. If the rider doesn't accept in time, another one is offered.

## REQ-477: See the customer's information before and during a trip

**Status:** Undeveloped · **Agreed:** Decided

The rider sees the customer's rating and other useful information, and their own chat with this customer. Suggested way: first name, photo if the customer allows it, number of trips, praise and how they like to be picked up (REQ-378). A rider never sees another rider's chat, and exact addresses follow REQ-275.

**Example:** Jamal gets a request from Salma. He sees 4.8 stars and 35 trips, and opens their old chat to remember which gate she uses.

**How to check:** A test rider sees the customer's rating and only their own chat. The phone number isn't shown, see REQ-478.

## REQ-480: Monthly summary for customers and riders

**Status:** Undeveloped · **Agreed:** Decided

Customers see the total they spent on rides each month. Suggested way: also the number of trips, total kilometres, total time and savings from discounts, with last month beside it. Riders see the same for their earnings (REQ-284). The numbers come from the finished trips, so they always match the receipts.

**Example:** At the end of December, Salma sees 22 trips, 180 km and Tk 3,400 spent. Jamal sees what he earned in the same month.

**How to check:** The monthly total is the same as the sum of that month's receipts. A refunded trip lowers the total.

## REQ-507: Pictures that show the way to the pickup place

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Grab has this. Our team takes its own pictures of metro stations, malls, hospitals and the airport first. Extends REQ-220.

**Example:** Salma comes out of a big metro station. Three pictures show her which exit to use, and Jamal is waiting there.

**How to check:** A passenger at a test station finds the pickup place with the pictures only. An old picture can be replaced by admin.

## REQ-508: Live trip on the lock screen

**Status:** Undeveloped · **Agreed:** Decided

Uber has this on iPhone. Suggested way: iPhone and Android both show the minutes left, the number plate and the trip code without opening the app. Admin and the user can switch it off.

**Example:** Salma waits with her phone locked. She looks at the screen and sees that Jamal is 2 minutes away, with his number plate.

**How to check:** On both phones, the time on the lock screen changes with the trip and disappears when the trip ends.

## REQ-509: Book a ride in WhatsApp

**Status:** Undeveloped · **Agreed:** Decided

Uber has this in India. Suggested way: the price, the rider checks and the safety steps are the same as in the app. It needs a WhatsApp business account. The owner gets it.

**Example:** Salma's mother doesn't have the app. She sends her place in WhatsApp, gets the price and says yes.

**How to check:** A test ride booked in WhatsApp has the same price as in the app and appears in the trip history.

## REQ-516: Keep looking for a rider at busy times

**Status:** Undeveloped · **Agreed:** Suggested, then approved

GO in Japan has this, for up to 30 minutes. The customer presses once and can stop at any time. Admin sets the time. If no rider is found, the customer pays nothing. Extends REQ-259.

**Example:** It rains and every rider is busy. Salma presses "Keep looking" and puts her phone away. After eight minutes, Jamal accepts.

**How to check:** With no riders online, the search goes on for the set time and then ends with a clear message and no charge.

## REQ-517: Fixed airport price

**Status:** Undeveloped · **Agreed:** Suggested, then approved

GO in Japan has this. One price between an area and the airport, shown beside the normal price before booking. Admin sets the areas and prices. Extends REQ-380.

**Example:** Salma has an early flight. She sees the fixed airport price and pays exactly that, even though the road is full.

**How to check:** A test trip from a set area costs the fixed price, even with traffic. A trip from another area has the normal price.

## REQ-519: School rides in a package

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Careem has this in Dubai. A parent buys a number of rides to and from school at a fixed price. Cars first, with approved riders only. The parent is told when the child gets in and gets out. A guardian must agree first, see REQ-187.

**Example:** Salma buys 40 school rides for her son. Every morning she gets a message when he arrives at school.

**How to check:** Without the guardian's consent, the package can't start. In a test ride, the parent gets both messages.

## REQ-535: The rider sees the pickup place and where the passenger is now

**Status:** Undeveloped · **Agreed:** Decided

After the rider accepts a request, the map shows the exact pickup place. If the passenger moves away from it, the map shows two places: the chosen pickup place and where the passenger is now, with directions to the new place. Suggested way: the second place appears only when the passenger has moved more than a distance set by admin, because GPS can be wrong by several metres. The rider is told by voice and chooses when the directions change. After a big move, the passenger confirms the new pickup place and sees any price change first. The passenger's live place is shared only from the accept until the trip starts or is cancelled, and only with their location permission. Without it, only the pickup place shows. Extends REQ-220. While riding to the pickup place, the distance left always shows, in kilometres or metres. Suggested way: measured along the road, and in metres below 1 km.

**Example:** Salma books at the station gate, then walks to a shop out of the sun. Jamal's map shows the gate and the shop. He hears that she has moved, and the app leads him to the shop.

**How to check:** After accepting, a test rider sees the exact pickup place. When the test passenger walks 200 m away, both places show, and the directions can go to the new one. A passenger who stands still never gets a second place. After the trip starts or is cancelled, the rider no longer gets the passenger's place. The distance left is always visible and goes down as the rider comes closer.

## REQ-536: After accepting, the rider sees the kilometres and the total charge

**Status:** Undeveloped · **Agreed:** Decided

The rider sees the distance from the pickup place to the destination in kilometres and the total charge for the ride. Suggested way: also the distance to the pickup place, what the rider earns, and any fine from an earlier trip as its own line. The numbers change at once when the trip changes (REQ-263).

**Example:** Jamal accepts Salma's request. His screen says 7.4 km and 100 taka, so he knows the whole trip before he starts.

**How to check:** For a test trip, the kilometres and the total on the rider's screen match the booking and the receipt.

## REQ-537: Rider and passenger can both cancel after the accept

**Status:** Undeveloped · **Agreed:** Decided

Either person can cancel after the rider has accepted. Changing the pickup place or the destination is also possible (REQ-263). The other person is told at once. Suggested way: cancelling is possible until the trip starts. After that, the trip is ended early from the trip screen and the price is for the kilometres ridden. When the rider cancels, the app looks for another rider at the same price.

**Example:** Jamal's tyre goes flat after he accepts. He cancels, Salma sees it at once, and the app finds her another rider.

**How to check:** A test passenger and a test rider can each cancel after the accept. The other phone shows it at once, and the passenger is offered another rider.

## REQ-538: Whoever cancels gets a fine score, 20 taka for each score

**Status:** Undeveloped · **Agreed:** Decided

The person who cancels after the accept gets one fine score. For a customer, each score adds 20 taka to the next ride. Admin can change the 20 taka. A 100 taka ride then shows 120 taka: the fare and the fine, before booking. Uber and Grab also add it to the next ride. Suggested way for a rider: the same amount is taken from the next earnings. Suggested way for the details: the fine is its own line, so the fare stays the same. It is taken once. If the next ride is free, it waits for the next paid ride. The highest total is 100 taka, also a setting. A fine earns no points. On the rider's screen, a passenger's old fine is only called "Collected for the company", without the reason.

**Example:** Salma cancels after Jamal has ridden for six minutes. Her next ride costs 100 taka, and the app shows 120 taka with the words "20 taka for your cancelled trip".

**How to check:** After one cancel, a 100 taka ride shows 100 + 20 = 120 taka before booking, and the ride after that shows no fine. When admin changes 20 to 30, new fines use 30 and old ones stay 20. A rider's fine is taken once from the next earnings.

## REQ-539: A short free time to cancel

**Status:** Undeveloped · **Agreed:** Decided

Someone who cancels very soon after the accept gets no fine score. Uber gave 5 minutes in Dhaka, and Grab in Singapore gives 3. Suggested way: 3 minutes for both people, changed by admin. The screen shows how much free time is left.

**Example:** Salma chooses the wrong gate and cancels after one minute. She pays nothing.

**How to check:** A cancel after 2 minutes gives no fine score, and one after 4 minutes gives one. When admin changes the time, the next trip uses the new time.

## REQ-540: No fine when the other person is at fault, or for safety

**Status:** Undeveloped · **Agreed:** Decided

Grab takes no fee when the driver doesn't move, goes the wrong way, comes much later than promised or says "arrived" too early. Suggested way: also no fine when the rider asks the passenger to cancel, when the vehicle, number plate or person is different, and for an accident, an emergency or feeling unsafe. The person at fault gets the score instead, but a rider who is late because of the road or weather doesn't (REQ-282). The app checks the places and times by itself where it can. A claim that the app can't check, such as another vehicle or "the rider asked me to cancel", fines nobody until the team decides.

**Example:** Jamal accepts but doesn't move for ten minutes. Salma cancels and pays nothing.

**How to check:** For each reason in the list, a test cancel gives no fine to the person who isn't at fault. A rider who doesn't move for the set time gets the score, not the passenger.

## REQ-541: See the fine before you cancel, and choose a reason

**Status:** Undeveloped · **Agreed:** Decided

Uber shows the exact fee before the person confirms. Suggested way: the screen shows the fine, asks for a reason with one tap, and offers other choices first, such as changing the pickup place or asking for another rider.

**Example:** Salma taps "Cancel". The app says "This costs 20 taka on your next ride", so she changes the pickup place instead.

**How to check:** The amount on the cancel screen is the amount charged later. Nobody is fined without having seen it first, except for a no-show, where the warning comes while the rider waits.

## REQ-542: The fine goes to the person who lost time

**Status:** Undeveloped · **Agreed:** Decided

Grab gives the passenger's fee to the driver. A rule in Maharashtra, India, gives the driver's fine to the passenger. Suggested way: when a customer cancels, the fine goes to the rider who had already travelled, after the customer has paid it. When a rider cancels, the customer gets it as money off the next ride. Admin can change how much is passed on. The passenger gets the money off in advance only up to a set number of times each month. After that it waits until the rider's fine is taken, so nobody cancels on purpose for cheap rides.

**Example:** Jamal rode 2 km for a trip that Salma cancelled. When she pays the 20 taka on her next ride, it goes to him.

**How to check:** After a test passenger pays a 20 taka fine, the first rider gets the set share once. After a rider's cancel, the passenger's next ride is cheaper by the set share.

## REQ-543: A pause after many cancelled trips

**Status:** Undeveloped · **Agreed:** Decided

Grab in the Philippines pauses an account for 24 hours after too many cancels, for passengers and drivers. Suggested way: a warning first, then a pause. Free cancels count too, but cancels caused by the other person don't. Admin sets the number and the time. Pothole warnings and emergency help keep working during a pause. A person can ask for a review (REQ-178).

**Example:** Someone books and cancels five times in one evening. The app pauses new bookings until the next day and says why.

**How to check:** With the limit at 5, the fourth cancel gives a warning and the fifth a pause. The pause ends by itself. Warnings and the emergency button work during it.
