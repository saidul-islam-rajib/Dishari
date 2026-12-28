# Accounts and sign up

[All requirement areas](README.md)

## REQ-248: Account with a phone code for rides and orders

**Status:** Undeveloped · **Agreed:** Decided

Name and a phone number confirmed by a code. Warnings still need no account, see REQ-109. Pathao and Uber have this.

**Example:** Salma has used only the warnings so far. She wants to book a ride, so she enters her number and the code from the SMS.

**How to check:** A new user can book only after the code is confirmed. Warnings work without it.

## REQ-249: One account for every role

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The same person can be passenger, rider and courier, and switch between them. Each role has its own checks.

**Example:** Jamal carries passengers in the morning. In the evening he orders food for himself with the same account.

**How to check:** A test user switches roles without a second account. A role that isn't approved stays closed.

## REQ-250: Get an account back after a lost phone or changed number

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The old phone is signed out. Wallet money and trips stay safe during the change.

**Example:** Nila's phone is stolen. She signs in on a new phone after an identity check, and the thief is signed out.

**How to check:** After recovery, the old phone can't book, pay or see trips.

## REQ-251: Separate rules for each type of user

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Short, readable terms for passengers, riders, couriers, restaurants and shops. Accepted at sign up, and asked again when they change.

**Example:** Mitu opens a restaurant account. She reads one page about fees and refunds before she accepts.

**How to check:** The app keeps which rules each user accepted, and when.

## REQ-252: Saved places

**Status:** Undeveloped · **Agreed:** Decided

Home, work and others, added, changed or deleted by the user. Pathao and Uber have this.

**Example:** Salma goes to work every morning. She taps Work, and the destination is filled in.

**How to check:** A saved place fills in the pickup or destination with one tap.

## REQ-253: Show which services work here and now

**Status:** Undeveloped · **Agreed:** Decided

By area and opening hours. A closed service says when it opens. Pathao has this.

**Example:** Salma opens Food at 3 am. She sees "Opens at 9 am" and not an empty list.

**How to check:** In an area without food delivery, the app says so before the user fills in anything.

## REQ-254: Trip messages and adverts are separate

**Status:** Undeveloped · **Agreed:** Decided

Adverts can be switched off. Trip, order and safety messages always arrive. Pathao has this.

**Example:** Nila is tired of offers and switches them off. She still gets the message that her food has arrived.

**How to check:** With adverts off, a test advert doesn't arrive but a trip message does.

## REQ-255: Usable for people who see or hear less

**Status:** Undeveloped · **Agreed:** Decided

Large text, clear colours, screen reader support, and messages that don't depend on sound alone. Uber has this.

**Example:** Salma's mother has weak eyesight. She makes the text large and still books a ride by herself.

**How to check:** The main tasks can be finished with the largest text and with a screen reader.

## REQ-256: Close an account with an open trip, debt or balance

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The app shows what must be finished first, and returns wallet money before closing. Extends REQ-142.

**Example:** Jamal wants to leave. The app shows Tk 300 in his wallet, sends it to him, and then closes the account.

**How to check:** An account with a balance can't be closed until the money is returned.

## REQ-257: Points and levels

**Status:** Undeveloped · **Agreed:** Decided

Pathao gives points for spending and has four levels. Suggested way: points from finished trips and orders, spent on discounts. Never for speed or number of trips by riders.

**Example:** Salma collects points from her rides. She uses them for a discount on lunch.

**How to check:** Points appear after a finished trip and are taken back after a refund.

## REQ-258: Accounts for companies

**Status:** Undeveloped · **Agreed:** Decided

Pathao lets companies manage and pay for employees' trips. Suggested way: employee list, spending limits, allowed times and a monthly report.

**Example:** Salma's office pays for trips after 8 pm. At 9 pm she chooses Company, and the office pays.

**How to check:** A trip outside the company's rules isn't charged to the company.

## REQ-358: Another way to get the sign up code

**Status:** Undeveloped · **Agreed:** Suggested, then approved

If the SMS doesn't come, offer a call or another way, then a person. Everything already filled in is kept.

**Example:** Jamal's code never comes. He chooses "Call me" and finishes signing up.

**How to check:** With SMS switched off in a test, a new rider can still sign up.

## REQ-385: Family account

**Status:** Undeveloped · **Agreed:** Decided

One person pays for the family, follows their trips and gets messages. Older people and teenagers can have simple accounts. Suggested way: teenagers follow the under 18 rule in REQ-187.

**Example:** Salma's mother takes a CNG. Salma pays from her own phone and sees when her mother arrives.

**How to check:** The family owner sees a member's trip only after that member was told and agreed.

## REQ-386: Promo codes and inviting friends

**Status:** Undeveloped · **Agreed:** Decided

Codes can be typed or applied by themselves. A friend's first trip gives a discount. Follows REQ-328.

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

**Status:** Undeveloped · **Agreed:** Decided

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
