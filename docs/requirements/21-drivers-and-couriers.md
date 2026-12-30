# Drivers and couriers

[All requirement areas](README.md)

## REQ-277: Rider sign up with clear steps

**Status:** Ready to test · **Agreed:** Decided

Follows the way Uber and Pathao do it in Bangladesh. Suggested order: 1. City and an optional code from a friend. 2. Bike, CNG or car, with brand, model and number plate. 3. Clear face photo. 4. National ID and driving licence. 5. Vehicle registration and tax token, plus fitness and insurance papers where needed. 6. The BRTA certificate for the vehicle (REQ-209). 7. The safety lesson (REQ-278). 8. The team checks and approves. The app shows what is missing, what is being checked and why something was refused. It can be corrected and sent again. Admin can change the steps and papers for each vehicle type.

**Example:** Jamal's licence picture is not clear. The app tells him, and he sends a new one the same day.

**How to check:** A refused document shows a reason and can be replaced.

## REQ-278: Safety and app lesson before the first trip

**Status:** Ready to test · **Agreed:** Decided

Short, with a few questions at the end. Covers helmets, holes, passengers and emergencies. Pathao has this.

**Example:** Jamal learns what to do after a crash. He answers five questions and can then go online.

**How to check:** A new rider can't go online before passing.

## REQ-279: Go online and offline, and choose the work

**Status:** Undeveloped · **Agreed:** Decided

Rides, food or parcels, together or alone. Pathao and Uber have this.

**Example:** It is raining, so Jamal carries only parcels today. He gets no passengers.

**How to check:** A rider who chose only parcels gets no ride requests.

## REQ-280: Check that the real rider is using the account

**Status:** Ready to test · **Agreed:** Suggested, then approved

A face check from time to time, only while stopped. Needs consent and another way for people who can't use it.

**Example:** Jamal's cousin takes his phone to work for a day. The face check stops it before a passenger is at risk.

**How to check:** Another person's face can't go online with the account.

## REQ-281: Rest after long hours

**Status:** Undeveloped · **Agreed:** Suggested, then approved

A reminder first, then a pause. The hours are configurable.

**Example:** Jamal has been riding for ten hours. The app finishes his trip and then asks him to rest.

**How to check:** After the set hours, no new work is offered until the rest is finished.

## REQ-282: No reward or penalty that makes people ride fast

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Delivery times are set for safe speeds. A late arrival caused by road or weather is never punished.

**Example:** The food is ten minutes late because of a flooded road. Jamal loses nothing, and Salma sees the reason.

**How to check:** No bonus, rating or penalty in the system uses speed or a very short time.

## REQ-283: Danger warnings during deliveries too

**Status:** Later · **Agreed:** Suggested, then approved

The same warnings as REQ-195, for food, parcel and shop deliveries.

**Example:** Jamal carries three lunches. He hears about a hole, slows down, and the food arrives in one piece.

**How to check:** A hole on a delivery route gives a warning.

## REQ-284: Clear earnings page

**Status:** Undeveloped · **Agreed:** Decided

The rider sees each ride one by one, with what they earned from it in detail: price, fee, tips, bonuses and cuts. Also totals by day, week and month. Pathao and Uber have this.

**Example:** Jamal earned less than he expected. He opens the day and sees each trip and each cut.

**How to check:** The page's total equals the money paid out in a test week.

## REQ-285: Money owed after cash trips

**Status:** Undeveloped · **Agreed:** Decided

Cash must work fully from the first day. The rider keeps the cash and owes our fee. The amount is always visible, with a limit and an easy way to pay. Pathao has this.

**Example:** Jamal took cash all day and owes Tk 180. He pays it from bKash and continues working.

**How to check:** At the limit, new cash trips stop, and they start again right after payment.

## REQ-286: Pay riders on time

**Status:** Undeveloped · **Agreed:** Decided

Set days or on request. A failed payment is shown and tried again. Pathao and Uber have this.

**Example:** Jamal asks for his money on Thursday. The bank has a problem, and the app tells him when it will try again.

**How to check:** A failed test payout is visible to the rider and the team, and is never paid twice.

## REQ-287: Question a cut, a fine or a penalty

**Status:** Undeveloped · **Agreed:** Decided

Riders and passengers can both do this. A person checks it and answers with a reason. Admin or staff with permission can remove a fine score, and a wrong fine is paid back. Grab pays wrong fees back within 48 hours. Suggested way: a wrong fine that was already passed on is paid back by the company, and the other person keeps their share.

**Example:** Jamal is charged for a cancelled trip that wasn't his fault. He asks, and Sadia gives the money back.

**How to check:** Every question gets an answer within the set time. A removed fine is gone from the next ride, or paid back if it was already taken.

## REQ-288: Couriers on bicycles

**Status:** Later · **Agreed:** Decided

Pathao has cycle couriers. Suggested way: shorter distances, lighter loads and no driving licence needed.

**Example:** Rana has a bicycle and no licence. He delivers lunch boxes near his home.

**How to check:** A cyclist gets only orders within the set distance and weight.

## REQ-289: Accident cover for couriers

**Status:** Later · **Agreed:** Suggested, then approved

For food, parcel and shop deliveries. Extends REQ-218. The owner finds the insurance company.

**Example:** Rana falls while delivering. He sees what is covered and sends his claim from the app.

**How to check:** The cover can be read before the first delivery.

## REQ-396: Map of busy places

**Status:** Undeveloped · **Agreed:** Decided

Shows where many people want rides or deliveries now. Suggested way: it can be opened only when stopped.

**Example:** Jamal has no trips. He sees that many people wait near Place B and goes there.

**How to check:** The map matches the open requests in a test.

## REQ-397: Bonus goals and a leaderboard

**Status:** Undeveloped · **Agreed:** Decided

Pathao has both. Suggested way: safe riding counts, speed never does, and rest hours stay. Keeps REQ-281 and REQ-282.

**Example:** Jamal gets a bonus after 20 safe trips this week. He doesn't need to hurry for it.

**How to check:** No goal can be reached only by riding fast or skipping rest.

## REQ-398: Trips on the way home

**Status:** Undeveloped · **Agreed:** Decided

The rider sets a destination and gets trips in that direction, a few times a day.

**Example:** Jamal finishes at 8 pm and lives in Place A. He gets one last trip going that way.

**How to check:** Only requests in the chosen direction are offered.

## REQ-399: Owners with several vehicles

**Status:** Undeveloped · **Agreed:** Decided

Pathao lets car owners add cars and drivers and follow them.

**Example:** A man owns four cars. He sees today's trips and earnings for each one.

**How to check:** An owner sees only their own cars, and a driver knows about it.

## REQ-400: Book work times for food delivery

**Status:** Later · **Agreed:** Decided

Pathao gives couriers time slots by area. They can also cancel.

**Example:** Rana chooses 12 to 3 pm near his home. He gets lunch orders only in that area.

**How to check:** A full slot can't be booked, and a cancelled one opens again.

## REQ-401: Income papers for tax

**Status:** Undeveloped · **Agreed:** Decided

Weekly and yearly statements to download.

**Example:** Jamal needs proof of income for a loan. He downloads one page for the whole year.

**How to check:** The yearly statement equals the sum of all payouts.

## REQ-444: A fixed fee instead of a cut from every trip

**Status:** Undeveloped · **Agreed:** Decided

Pathao Nepal has this for drivers. The rider pays a fixed fee and keeps the full price of each trip. The fee is a ride package, see REQ-482 to REQ-484. Suggested way: if admin offers both a cut and a package, the app shows which one costs the rider less.

**Example:** Jamal rides every day, so he picks the fixed fee. He keeps the full 120 taka from a 120 taka trip.

**How to check:** In a test week, a rider with the fixed fee gets the full price of every trip. The fee is taken once.

## REQ-450: Admin chooses what riders pay us

**Status:** Undeveloped · **Agreed:** Decided

Every choice is a setting, not fixed in the code: we take a cut from each trip, take a fixed fee (REQ-444), take nothing, give discounts, or make chosen riders free. Suggested way: admin can set it for everyone, for an area, for a group or for one rider, with a start and end date. The rider sees the fee before accepting a trip. A change never touches a trip that has already started. Only roles with permission can change it, and every change is recorded.

**Example:** Admin makes the first month free for every new rider. Jamal keeps the full 120 taka from each trip. Next month a small cut starts, and the app tells him a week before.

**How to check:** Five test riders have five settings: a cut, a fixed fee, free, a discount, and free until a date. Each one gets the right amount after the same trip. After a change, old trips keep their old fee.

## REQ-482: Ride packages by days, time or kilometres

**Status:** Undeveloped · **Agreed:** Decided

Riders buy a package and keep the full price of each trip. Admin creates, prices, changes and stops packages in the dashboard. Uber sells time and earnings passes in Bangladesh, and Pathao Nepal sells 24-hour, 7-day and 30-day passes. No kilometre package was found in either app, so that one is our own. Suggested way: call it a "ride package", not points, because points are rewards (REQ-257 and REQ-493). Only kilometres with a passenger count. A price change never touches a package already bought.

**Example:** Jamal rides only on Fridays, so he buys a 1-day package. Karim rides a little every day, so he buys 100 km and uses it slowly.

**How to check:** Admin creates a 1-day, a 7-day and a 100 km package without a new app version. A 10 km trip takes exactly 10 km from the kilometre package.

## REQ-483: Pay for a ride package by mobile banking or bank

**Status:** In development · **Agreed:** Decided

Mobile banking (MFS) such as bKash or Nagad, or a bank account. Suggested way: the package starts by itself when the payment is confirmed, and the rider gets a receipt. A failed payment gives no package. A payment made twice is returned. Admin sees every sale. Agents make the app ready to connect, see REQ-215.

**Example:** Karim pays for 100 km with bKash. A few seconds later the app shows 100 km left and a receipt.

**How to check:** A confirmed test payment starts the package once, even if the message comes twice. A failed one starts nothing.

## REQ-484: Ride requests come only with an active package

**Status:** Undeveloped · **Agreed:** Decided

A checked rider with an active package gets ride requests and can accept them. Without one, the app shows the packages instead. Riders that admin made free, or who pay a cut, need no package (REQ-450). Suggested way: the app warns before a package ends. A trip that has started always finishes, with no extra charge, even if the package ends on the way. Pothole warnings never need a package.

**Example:** Jamal's package ends at 6 pm, but he is still carrying Salma. The trip finishes as normal. Then the app asks if he wants a new package.

**How to check:** A rider without a package gets no request. After buying one, requests come. A package that ends during a trip doesn't stop the trip.

## REQ-497: Helmet photo before going online

**Status:** Ready to test · **Agreed:** Decided

Uber has this in India. Suggested way: the app asks for a photo from time to time, only while the rider has stopped. Without a helmet in the photo, the rider can't go online. If the check is wrong, a person looks at it. Admin sets how often.

**Example:** Jamal wants to start work. The app asks for a photo with his helmet. He takes it at home and goes online.

**How to check:** A photo with a helmet lets the rider go online. One without a helmet doesn't. The app never asks during a ride.

## REQ-502: Private feedback on riding style

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Yango has this. After the ride, the rider sees hard braking, sharp moves and speed. Only the rider sees it, and it never costs money or work. It must follow REQ-282.

**Example:** After work, Jamal sees that he braked hard three times on one road. Next day he rides there more slowly.

**How to check:** A test ride with three hard brakes shows three. No other person or role can open it.

## REQ-503: Notice before a trip in a risky area

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Yango has this. The rider sees the notice before accepting and can refuse without a penalty. The team sets the area with a reason and an end date. Extends REQ-338.

**Example:** A road is flooded tonight. Jamal gets a trip there, reads the notice and refuses. His rating stays the same.

**How to check:** A trip into a test area shows the notice first. Refusing doesn't change the rider's rating. The notice ends on its date.

## REQ-504: Women riders can choose women customers only

**Status:** Undeveloped · **Agreed:** Decided

Uber and DiDi have this. REQ-272 is the same choice for customers. Suggested way: a switch the rider can change at any time.

**Example:** Nila works in the evening and switches this on. She gets requests only from women customers.

**How to check:** With the switch on, the rider gets requests only from women customers. After switching it off, all requests come again.

## REQ-515: Check the customer's identity for some cash trips

**Status:** In development · **Agreed:** Suggested, then approved

Cabify and inDrive have this. Asked only in cases that admin sets, for example a new account late at night. The app gives the reason and another way to pass, such as paying digitally. Riders are checked in REQ-280.

**Example:** A new customer wants a long cash trip at midnight. The app asks for a face photo first. After it matches, Jamal gets the request.

**How to check:** A test case set by admin asks for the check, and other trips don't. Paying digitally passes it.

## REQ-518: Keep a good place in the airport line after a short trip

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Freenow has this in the United Kingdom. A rider who gets a short trip from the airport goes back near the front of the line. Admin sets what counts as short. Extends REQ-380.

**Example:** Jamal waits an hour at the airport and gets a trip of only 2 km. When he comes back, he is near the front again.

**How to check:** After a short test trip, the rider is back near the front. After a long one, the rider starts at the end.

## REQ-520: Bike service reminder

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Xanh SM in Vietnam has this. By kilometres ridden, the app reminds the rider about brakes, tyres and oil. The rider confirms when it is done. Admin and the rider can change the kilometres. Never shown while riding.

**Example:** Karim has ridden 2,000 km since his last oil change. After he parks, the app reminds him. He changes the oil and taps Done.

**How to check:** After the set test kilometres, one reminder comes when the bike has stopped. After the rider confirms, the count starts again.
