# Accounts and sign up

[All requirement areas](README.md)

## REQ-248: Account with a phone code for rides and orders

**Status:** In development · **Agreed:** Decided

Name and a phone number confirmed by a code. By default the code comes in WhatsApp, see REQ-454. Warnings still need no account, see REQ-109. Pathao and Uber have this.

**Example:** Salma has used only the warnings so far. She wants to book a ride, so she enters her number and the code from WhatsApp.

**How to check:** A new user can book only after the code is confirmed. Warnings work without it.

## REQ-249: Everyone starts as a customer, then can add a rider profile

**Status:** In development · **Agreed:** Decided

Every registration makes a customer account. From it, the customer can open a rider profile, also called a business profile, with the steps in REQ-277. It is one account, and the person can switch between the two. Each role has its own checks. A courier profile can be added the same way later.

**Example:** Jamal registers as a customer and books a few rides. Later he wants to earn, so he opens a rider profile in the same account. After his papers are approved, he can switch between the two.

**How to check:** A new account is always a customer. The rider part stays closed until the rider profile is approved.

## REQ-250: Get an account back after a lost phone or changed number

**Status:** In development · **Agreed:** Suggested, then approved

The old phone is signed out. Wallet money and trips stay safe during the change.

**Example:** Nila's phone is stolen. She signs in on a new phone after an identity check, and the thief is signed out.

**How to check:** After recovery, the old phone can't book, pay or see trips.

## REQ-251: Separate rules for each type of user

**Status:** In development · **Agreed:** Suggested, then approved

Short, readable terms for passengers, riders, couriers, restaurants and shops. Accepted at sign up, and asked again when they change.

**Example:** Mitu opens a restaurant account. She reads one page about fees and refunds before she accepts.

**How to check:** The app keeps which rules each user accepted, and when.

## REQ-252: Save Home, Office, Parking and your own places

**Status:** Undeveloped · **Agreed:** Decided

People can add or pin their home, office, parking and any other place, like in Google Maps. They can change or delete each one. Pathao and Uber have saved places too. Suggested way: add a place by search, by a pin on the map or by "I am here now". Each place has a name and an icon, and shows on the map and first in the search. Parking is one tap after a ride, and the old parking place is replaced. Saved places are private: other people never see them.

**Example:** Salma goes to work every morning. She taps Office, and the destination is filled in. Karim parks near a big market and taps Parking, so he finds his bike again later.

**How to check:** Home, Office, Parking and one own place can each be added, changed and deleted. A saved place fills in the pickup or destination with one tap. Another user can't see it.

## REQ-253: Show which services work here and now

**Status:** Undeveloped · **Agreed:** Decided

By area and opening hours. A closed service says when it opens. Pathao has this. Like Uber, one page shows every service, with a label on those that have a discount.

**Example:** Salma opens Food at 3 am. She sees "Opens at 9 am" and not an empty list.

**How to check:** In an area without food delivery, the app says so before the user fills in anything.

## REQ-254: Trip messages and adverts are separate

**Status:** Undeveloped · **Agreed:** Decided

Adverts can be switched off. Trip, order and safety messages always arrive. Pathao has this.

**Example:** Nila is tired of offers and switches them off. She still gets the message that her food has arrived.

**How to check:** With adverts off, a test advert doesn't arrive but a trip message does.

## REQ-255: Usable for people who see or hear less

**Status:** In development · **Agreed:** Decided

Large text, clear colours, screen reader support, and messages that don't depend on sound alone. Uber has this.

**Example:** Salma's mother has weak eyesight. She makes the text large and still books a ride by herself.

**How to check:** The main tasks can be finished with the largest text and with a screen reader.

## REQ-256: Close an account with an open trip, debt or balance

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The app shows what must be finished first, and returns wallet money before closing. Extends REQ-142.

**Example:** Jamal wants to leave. The app shows Tk 300 in his wallet, sends it to him, and then closes the account.

**How to check:** An account with a balance can't be closed until the money is returned.

## REQ-257: Points and levels: 2 points for every 100 taka

**Status:** Undeveloped · **Agreed:** Decided

A customer gets 2 points for every 100 taka spent on rides. 5,000 points give a full day of free rides, see REQ-492. Pathao also gives points for spending and has four levels. Suggested way: admin can change the 2 points and the 100 taka. Points come after a finished trip, from the money the customer really paid, and are taken back after a refund. Riders have their own points, see REQ-493.

**Example:** Salma pays 250 taka for a ride to her office. After the trip, 5 new points appear. Her next ride is cancelled, so it gives no points.

**How to check:** A paid 100 taka ride gives 2 points, and a paid 250 taka ride gives 5. A free or cancelled ride gives none. A refund takes the points back.

## REQ-258: Accounts for companies

**Status:** Undeveloped · **Agreed:** Decided

Pathao lets companies manage and pay for employees' trips. Suggested way: employee list, spending limits, allowed times and a monthly report. Uber also has a business profile for one person, and sends receipts to expense tools.

**Example:** Salma's office pays for trips after 8 pm. At 9 pm she chooses Company, and the office pays.

**How to check:** A trip outside the company's rules isn't charged to the company.

## REQ-358: Another way to get the sign up code

**Status:** Ready to test · **Agreed:** Suggested, then approved

If the WhatsApp code doesn't come, or the person has no WhatsApp, offer SMS, email or a call, as switched on by admin (REQ-454), then a person. Everything already filled in is kept.

**Example:** Jamal has no WhatsApp, so his code never comes. He chooses "Send an SMS" and finishes signing up.

**How to check:** With WhatsApp switched off in a test, a new rider can still sign up.

## REQ-385: Family account

**Status:** Undeveloped · **Agreed:** Decided

One person pays for the family, follows their trips and gets messages. Older people and teenagers can have simple accounts. Suggested way: teenagers follow the under 18 rule in REQ-187. Uber has three kinds of member: teenager (13 to 17) with extra safety, adult, and senior with a simpler app and help with booking.

**Example:** Salma's mother takes a CNG. Salma pays from her own phone and sees when her mother arrives.

**How to check:** The family owner sees a member's trip only after that member was told and agreed.

## REQ-386: Promo codes and inviting friends

**Status:** Undeveloped · **Agreed:** Decided

Codes can be typed or applied by themselves. A friend's first trip gives a discount. Follows REQ-328. Like Uber, if there are several codes, the one that saves the most is used. Each code shows how many uses are left and its last day. The invite page shows the reward for both people, its limit for each trip, how long it is valid, and common questions.

**Example:** Salma invites Nila. After Nila's first ride, both get a discount.

**How to check:** A code gives the shown discount once, and an old code is refused with a reason.

## REQ-387: Monthly membership

**Status:** Undeveloped · **Agreed:** Decided

Like Uber One: lower delivery fees and discounts. Suggested way: the price and the way to stop are always clear.

**Example:** Salma orders lunch every day. She becomes a member and pays no delivery fee.

**How to check:** A member gets the discount, and can stop the membership in two taps.

## REQ-388: Gift cards

**Status:** Undeveloped · **Agreed:** Decided

Money for rides or food given to another person, like Uber.

**Example:** Salma sends her brother Tk 500 for food on his birthday.

**How to check:** One gift code can be used only up to its value.

## REQ-389: Sign in with fingerprint or face

**Status:** In development · **Agreed:** Decided

Pathao has this. A PIN is always possible instead.

**Example:** Nila opens the app with her finger and doesn't wait for a code.

**How to check:** Sign in works with a fingerprint, and with a PIN when the finger isn't read.

## REQ-390: Book by voice, calendar or shortcut

**Status:** Undeveloped · **Agreed:** Decided

Uber works with voice helpers and calendars. Asks permission first.

**Example:** Salma says, "Get me a bike to work." The app shows the price, and she taps yes.

**How to check:** A spoken test request opens a booking that must still be confirmed.

## REQ-391: Use the app on a car screen

**Status:** Undeveloped · **Agreed:** Decided

Uber drivers can use Android Auto, Apple CarPlay and similar screens.

**Example:** A driver's phone is in the car's holder. The route and the hole warning appear on the car's own screen.

**How to check:** The map, warnings and trip buttons work on a test car screen.

## REQ-434: Missions with rewards for customers

**Status:** Undeveloped · **Agreed:** Decided

Pathao calls it Streak. For example, finish a number of rides or food orders before the time ends and get a promo code, a discount or points. Cancelled and refunded orders don't count. Suggested way: only for customers, never for riders, so nobody rides fast for it (REQ-282).

**Example:** Salma gets a mission: three rides this week. After the third ride, she gets a discount code.

**How to check:** A test mission shows the progress, the time left and the reward. A cancelled order doesn't count, and the reward comes once.

## REQ-454: Admin decides how sign up codes are sent

**Status:** Ready to test · **Agreed:** Decided

A code can be sent by WhatsApp, by SMS or by email. By default the person gives a phone number and the code comes in WhatsApp. Admin decides all of this in the dashboard. Suggested way: admin can switch each way on or off, set the order, the code length, how long it works, how many tries are allowed and how long to wait before a new code. At least one way always stays on. Someone who signs up by email still confirms a phone number before rides and uploads (REQ-185, REQ-248).

**Example:** Salma signs up with her phone number and gets the code in WhatsApp. One day WhatsApp has a problem, so admin changes the default to SMS. The next person gets an SMS, and nobody has to update the app.

**How to check:** A new user gets the code in WhatsApp without changing anything. Admin then changes the default to SMS and later to email, and each new sign up follows it without a new app version. The last working way can't be switched off.

## REQ-457: Partner benefits for each points level

**Status:** Undeveloped · **Agreed:** Decided

Pathao's app shows discounts from other companies for each level, with an end date. Extends REQ-257. Suggested way: admin adds, changes and ends each benefit in the dashboard. The owner finds the partner companies.

**Example:** Salma reaches the next level. She now sees a car wash discount with the date when it ends.

**How to check:** A test benefit is shown only to the chosen level and disappears after its end date.

## REQ-458: Inbox groups and offer codes

**Status:** Undeveloped · **Agreed:** Decided

Adds to the message box in REQ-395. Uber's inbox has groups for offers, support, updates and important messages, and a place to type an offer code. Pathao's shows the number of new messages. Offers can be switched off, but safety and account messages can't. Works with REQ-349 on fake messages.

**Example:** Karim has 12 new messages. He taps "Important" and sees the notice about the closed road at once. The offers can wait.

**How to check:** Each test message appears in the right group and is counted as new until it is opened. A typed code is added to the offers.

## REQ-459: Offers and notices on the home page, changed by admin

**Status:** Undeveloped · **Agreed:** Decided

Pathao's app has a Spotlight row, an Offers page with filters, and a filter for notices. Suggested way: admin adds, orders and ends each card in the dashboard. No card appears while riding or covers a warning.

**Example:** Admin adds a card about safe riding in the rain. Everyone sees it on the home page that week, and then it disappears by itself.

**How to check:** Admin adds a card with an end date. It appears without a new app version and disappears on time.

## REQ-460: Connect a Facebook or Apple account

**Status:** Undeveloped · **Agreed:** Decided

Pathao's app has both in the profile. Suggested way: it makes the next sign in quicker and can be disconnected at any time. The phone number is still confirmed, as in REQ-454. Admin can switch each one on or off. Like Uber, one page lists every connected app and every other company's app with access, and each can be removed.

**Example:** Nila connects her Apple account. After she buys a new phone, she signs in with one tap.

**How to check:** A test user connects an account, signs in with it, and disconnects it without losing the account.

## REQ-463: One account page for everything

**Status:** Undeveloped · **Agreed:** Decided

As in Pathao's app: profile, business profile, saved places, promos, language, phone permissions, safety, emergency help, support requests, policies, what is new, rate the app, become a rider, and log out. Extra pages can be added by admin settings. Like Uber, it also has settings and a way to switch between accounts.

**Example:** Nila wants to change the language. She opens her account page and finds it at once.

**How to check:** A new user finds each item from the account page in two taps or fewer.

## REQ-466: Contacts and saved groups

**Status:** Undeveloped · **Agreed:** Decided

Uber has both. Suggested way: used for booking for someone else, sharing a trip and splitting a price. People are added one by one, so the app never reads the whole phone book (REQ-348).

**Example:** Salma saves a group called "Office". When four of them share a car, she splits the price with the group in one tap.

**How to check:** A saved group can be chosen in one tap when a trip is shared or a price is split.

## REQ-469: Choose how the team contacts you

**Status:** Undeveloped · **Agreed:** Decided

Uber lets people choose the way and the kind of messages. Suggested way: WhatsApp, SMS, email, call or app message for each kind. Safety and trip messages can't be switched off. Extends REQ-254.

**Example:** Jamal doesn't like calls. He chooses WhatsApp for support answers and switches offers off.

**How to check:** A test user who chose email gets support answers by email, and still gets trip messages in the app.

## REQ-470: Light, dark or the same look as the phone

**Status:** Undeveloped · **Agreed:** Decided

Uber has this. Suggested way: the look can also change by itself at night. Warnings stay easy to read in both looks.

**Example:** Karim rides home late. The app turns dark by itself, so the screen doesn't blind him.

**How to check:** Every main screen is clear in both looks, also in strong sun and at night.
