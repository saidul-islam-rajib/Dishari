# Ride services

[All requirement areas](README.md)

## REQ-192: Ride services like Uber and Pathao

**Status:** In development · **Agreed:** Decided

Bike ride, sharing and the other main services those apps have. The details come from a study of both apps first. Rides come now. The other services come later, see REQ-451.

**Example:** Salma needs to get to work. She opens the same app, asks for a bike ride, and Karim accepts it and takes her there.

**How to check:** Each main service found in the study has its own requirement, and a test ride works from request to finish.

## REQ-193: More accurate maps than those apps

**Status:** In development · **Agreed:** Decided

The owner finds their maps wrong in some places.

**Example:** In another app the pin puts Karim on the wrong side of a divided road, and he loses ten minutes. Here the pin is at the right gate, and he finds Salma at once.

**How to check:** At a set of known problem places, our pin and route are closer to the real place.

## REQ-194: Clearer and more accurate screens than those apps

**Status:** In development · **Agreed:** Decided

The owner finds their screens wrong or unclear in some cases.

**Example:** Salma opens the app for the first time and books a ride without asking anyone for help. The screen shows the right price, place and rider.

**How to check:** New users finish the main tasks without help, and the screen always matches the real trip.

## REQ-195: Danger warnings during rides

**Status:** In development · **Agreed:** Decided

Pothole detection from pictures and video, the hole map and the ride services are all in one app. Warnings work from the start to the end of every ride. This is the extra help our app gives on top of ride services.

**Example:** Karim is taking Salma to work. The app shows the way and also warns him about a deep hole, so both of them arrive safely.

**How to check:** During a booked ride, saved holes at the start, middle and end of the route all give a warning. A hole found from video appears on the same map.

## REQ-222: Nothing Pathao offers is left out

**Status:** Undeveloped · **Agreed:** Decided

The list keeps every service Pathao has, plus our road safety features. Rides are built now, and the services marked Later can be added in the future (REQ-451). Making riders safe and life easier for riders and passengers is the aim.

**Example:** The team opens Pathao and our list side by side. Every service in Pathao has a matching number in our list.

**How to check:** Before final approval, Pathao's full service list is checked again. Each service has a requirement here.

## REQ-223: Car rides

**Status:** Undeveloped · **Agreed:** Decided

Suggested way: the same steps as bike rides, with car types and seats.

**Example:** Salma's family of four needs to go out in the rain. She chooses a car instead of a bike and sees the price first.

**How to check:** A test car trip works from request to receipt.

## REQ-224: CNG rides

**Status:** Undeveloped · **Agreed:** Decided

Suggested way: the same steps as bike rides, with the official government fare shown and editable by admin. By news reports it is Tk 40 for the first 2 km, Tk 12 for each km after that and Tk 2 a minute for waiting. The app never charges more than the official fare. The owner confirms it with BRTA.

**Example:** Salma wants a CNG but doesn't want to bargain at the roadside. She sees the price in the app and books one.

**How to check:** A test CNG trip works from request to receipt, and the price is never above the official fare.

## REQ-225: Vehicle rentals

**Status:** Later · **Agreed:** Decided

Suggested way: rent a vehicle with a driver for some hours or a day. The owner finds the vehicle owners. Agents build the app side.

**Example:** Nila needs a car for a full day of family visits. She books it for ten hours and knows the price before the day starts.

**How to check:** A test rental works from booking to return, with the full price shown first.

## REQ-226: Food delivery

**Status:** Later · **Agreed:** Decided

Suggested way: restaurants, menus, order tracking, and refunds for wrong orders. The owner finds the restaurants. Agents build the app side.

**Example:** Salma orders lunch. She sees when the restaurant finishes it and when Jamal will arrive with it.

**How to check:** A test order goes from restaurant to door, with live tracking.

## REQ-227: Parcel and courier delivery

**Status:** Later · **Agreed:** Decided

Suggested way: pickup, tracking, a code at delivery, and a list of items that can't be sent. Uber lets people send or receive, shows common item types, and has deliveries for businesses.

**Example:** Nila sends documents to her brother. Jamal delivers them after her brother shows the code.

**How to check:** A test parcel is tracked, and is handed over only with the right code.

## REQ-228: Online shop

**Status:** Later · **Agreed:** Decided

Suggested way: buy everyday items from shops and have them delivered. The owner finds the shops. Agents build the app side.

**Example:** Salma runs out of rice in the evening. She buys it in the app, and a rider brings it.

**How to check:** A test order is bought, delivered and refunded.

## REQ-229: Wallet inside the app

**Status:** Later · **Agreed:** Decided

Like Pathao Pay. Suggested way: work with a licensed company. The owner handles the licence and partner. Agents make the app ready to connect.

**Example:** Salma has no cash. She pays Jamal from the money in her app wallet.

**How to check:** The wallet balance always matches the payment records in a test.

## REQ-230: Start a trip with a rider met on the street

**Status:** Undeveloped · **Agreed:** Decided

Like Pathao Connect. Suggested way: link both phones with a code, so the trip has a record and safety help.

**Example:** Salma meets Jamal standing at a corner. She enters his code, so the trip has a price, a record and trip sharing.

**How to check:** Entering the code starts a recorded trip on both phones.

## REQ-442: Helicopter booking

**Status:** Later · **Agreed:** Decided

Pathao Nepal has this through an airline. The owner finds the licensed partner. Agents build the app side.

**Example:** A family of four wants to see the hills from the air. They see the price and the rules, and then book in the app.

**How to check:** A test booking shows the full price, the seats and the cancel rules before payment. It matches the partner's record.

## REQ-443: Home repair and moving house

**Status:** Later · **Agreed:** Decided

Pathao Nepal has both. Suggested way: checked workers, a clear price before the work starts, and ratings. The owner finds the partners.

**Example:** Habib moves to a new flat. He books two workers and a van, and sees the price before they come.

**How to check:** A test booking for each one shows the price, the worker's name and the time. The final price can't change without the customer's yes.

## REQ-451: Rides and road safety now, other services later

**Status:** Undeveloped · **Agreed:** Decided

Food, restaurants, parcels, shop and similar services come after the first launch. Their rows stay in the list with the status Later. Suggested way: now means rides, potholes and road safety, maps, ride payments, chat, support, safety, accounts and admin. Where another row names both rides and a later service, only the ride part is built now. Rentals, the full wallet and the map service for other businesses are also Later unless the owner says otherwise.

**Example:** The developer agent looks for its next work. It skips the food rows, because they say Later, and starts with booking a bike ride.

**How to check:** No agent has started a row marked Later. The first app shows no button for a service that isn't ready.
