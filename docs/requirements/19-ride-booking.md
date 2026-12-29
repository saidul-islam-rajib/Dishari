# Ride booking

[All requirement areas](README.md)

## REQ-209: Government approval before any paid ride

**Status:** Undeveloped · **Agreed:** Decided

Suggested way: A BRTA certificate for the company and for each vehicle. The policy was under review in December 2026, so check it again before building. The owner gets the licence. Agents build the switch that keeps booking off until it is saved.

**Example:** The app is ready, but the certificate is not. Booking stays switched off until it arrives.

**How to check:** Booking can't be switched on without a valid saved certificate.

## REQ-210: Check riders and vehicles

**Status:** Undeveloped · **Agreed:** Decided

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

Suggested way: The same price for passenger and rider, with the discount, our fee and the rider's earning shown. Follows BRTA's price rules, reported in May 2026 as no bidding and a fee of 15% at most.

**Example:** Salma has a discount. Jamal sees it before he accepts, so they don't argue at the end.

**How to check:** Both screens and the receipt show the same price, and nothing such as pickup, insurance or VAT is added after booking.

## REQ-213: Report demands for extra money and trips outside the app

**Status:** Undeveloped · **Agreed:** Decided

Pathao has this.

**Example:** A rider asks for Tk 100 more. Salma reports it with one tap after the trip.

**How to check:** The report carries the trip and price record.

## REQ-214: Fair accepting and cancelling

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The rider sees the pickup area, destination area and pay before accepting. Only the person who caused a cancellation can be charged.

**Example:** Jamal cancels the trip, so Salma pays nothing.

**How to check:** When a rider cancels, the passenger is never charged.

## REQ-215: Payments

**Status:** Undeveloped · **Agreed:** Decided

Suggested way: Cash, bKash or similar, cards, tips, refunds and paying the riders, through a licensed payment company. The owner finds the payment company. Agents make the app ready to connect to it.

**Example:** A payment fails after a trip and Salma tries again. She is charged only once.

**How to check:** The same payment sent twice is charged once.

## REQ-216: Passenger safety

**Status:** Undeveloped · **Agreed:** Decided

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

**How to check:** Phone numbers stay hidden from both people.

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

## REQ-263: Add a stop or change the destination

**Status:** Undeveloped · **Agreed:** Decided

The new price is shown, and both people must agree before it changes. Uber has this.

**Example:** On the way home Salma needs medicine. She adds a stop, sees Tk 30 more, and Jamal accepts.

**How to check:** The price changes only after both accept.

## REQ-264: Waiting time and a missing passenger

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Free waiting minutes, then a shown charge. After a set time the rider can leave.

**Example:** Jamal waits ten minutes and calls twice. Salma doesn't come, so he can leave and is paid for his time.

**How to check:** A no-show follows the set times, and the rider's place at the pickup is recorded.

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

Between passenger, rider, courier and receiver. Both people keep the full history, see REQ-365. After the trip, the choice in REQ-419 decides if new messages can be sent. Uber has this.

**Example:** Jamal can't find the gate. He calls Salma through the app, and later nobody has the other's number.

**How to check:** Neither person can see the other's number, during or after the trip.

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

Date, route, price parts and rider, kept for the user. Pathao and Uber have this.

**Example:** Salma's office asks for proof of travel. She opens last week's trip and sends the receipt.

**How to check:** Every finished trip has a receipt that matches the payment.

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

The app asks once, and the user chooses the people and the hours. Extends REQ-202.

**Example:** Nila turns it on. After 9 pm, her sister gets the trip link without Nila doing anything.

**How to check:** A night trip is shared only for users who said yes.

## REQ-372: Follow the rider live on the map

**Status:** Undeveloped · **Agreed:** Decided

Before and during the trip, with arrival time, name, photo, number plate, vehicle and rating.

**Example:** Salma sees Jamal two minutes away. She goes down, checks the number plate and gets on.

**How to check:** The map and arrival time stay correct during a test trip.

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

Such as a quiet trip, or how to be told on arrival: a call, a message or waiting at the gate.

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
