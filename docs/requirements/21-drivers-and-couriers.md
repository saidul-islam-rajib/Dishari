# Drivers and couriers

[All requirement areas](README.md)

## REQ-277: Rider sign up with clear steps

**Status:** Undeveloped · **Agreed:** Decided

Follows the way Uber and Pathao do it in Bangladesh. Suggested order: 1. City and an optional code from a friend. 2. Bike, CNG or car, with brand, model and number plate. 3. Clear face photo. 4. National ID and driving licence. 5. Vehicle registration and tax token, plus fitness and insurance papers where needed. 6. The BRTA certificate for the vehicle (REQ-209). 7. The safety lesson (REQ-278). 8. The team checks and approves. The app shows what is missing, what is being checked and why something was refused. It can be corrected and sent again. Admin can change the steps and papers for each vehicle type.

**Example:** Jamal's licence picture is not clear. The app tells him, and he sends a new one the same day.

**How to check:** A refused document shows a reason and can be replaced.

## REQ-278: Safety and app lesson before the first trip

**Status:** Undeveloped · **Agreed:** Decided

Short, with a few questions at the end. Covers helmets, holes, passengers and emergencies. Pathao has this.

**Example:** Jamal learns what to do after a crash. He answers five questions and can then go online.

**How to check:** A new rider can't go online before passing.

## REQ-279: Go online and offline, and choose the work

**Status:** Undeveloped · **Agreed:** Decided

Rides, food or parcels, together or alone. Pathao and Uber have this.

**Example:** It is raining, so Jamal carries only parcels today. He gets no passengers.

**How to check:** A rider who chose only parcels gets no ride requests.

## REQ-280: Check that the real rider is using the account

**Status:** Undeveloped · **Agreed:** Suggested, then approved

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

## REQ-287: Question a cut or a penalty

**Status:** Undeveloped · **Agreed:** Suggested, then approved

A person checks it and answers with a reason.

**Example:** Jamal is charged for a cancelled trip that wasn't his fault. He asks, and Sadia gives the money back.

**How to check:** Every question gets an answer within the set time.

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

Riders buy a package and keep the full price of each trip. Admin creates, prices, changes and stops packages in the dashboard. Uber sells time and earnings passes in Bangladesh, and Pathao Nepal sells 24-hour, 7-day and 30-day passes. No kilometre package was found in either app, so that one is our own. Suggested way: call it a "ride package", not points, because points are the customers' rewards (REQ-257). Only kilometres with a passenger count. A price change never touches a package already bought.

**Example:** Jamal rides only on Fridays, so he buys a 1-day package. Karim rides a little every day, so he buys 100 km and uses it slowly.

**How to check:** Admin creates a 1-day, a 7-day and a 100 km package without a new app version. A 10 km trip takes exactly 10 km from the kilometre package.

## REQ-483: Pay for a ride package by mobile banking or bank

**Status:** Undeveloped · **Agreed:** Decided

Mobile banking (MFS) such as bKash or Nagad, or a bank account. Suggested way: the package starts by itself when the payment is confirmed, and the rider gets a receipt. A failed payment gives no package. A payment made twice is returned. Admin sees every sale. Agents make the app ready to connect, see REQ-215.

**Example:** Karim pays for 100 km with bKash. A few seconds later the app shows 100 km left and a receipt.

**How to check:** A confirmed test payment starts the package once, even if the message comes twice. A failed one starts nothing.

## REQ-484: Ride requests come only with an active package

**Status:** Undeveloped · **Agreed:** Decided

A checked rider with an active package gets ride requests and can accept them. Without one, the app shows the packages instead. Riders that admin made free, or who pay a cut, need no package (REQ-450). Suggested way: the app warns before a package ends. A trip that has started always finishes, with no extra charge, even if the package ends on the way. Pothole warnings never need a package.

**Example:** Jamal's package ends at 6 pm, but he is still carrying Salma. The trip finishes as normal. Then the app asks if he wants a new package.

**How to check:** A rider without a package gets no request. After buying one, requests come. A package that ends during a trip doesn't stop the trip.
