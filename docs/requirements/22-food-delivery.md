# Food delivery

[All requirement areas](README.md)

## REQ-290: Restaurant sign up and check

**Status:** Later · **Agreed:** Decided

Trade licence, Food Safety Authority registration, address, bank details and pictures. By news reports, this registration is required since 1 November 2026 and lasts three years. A restaurant that has only applied is marked "Registration applied for". Pathao has this.

**Example:** Mitu sends her papers. Rafi checks them, and her restaurant opens in the app the next day.

**How to check:** A restaurant can't be seen by customers before the team approves it.

## REQ-291: Restaurant manages its own menu

**Status:** Later · **Agreed:** Suggested, then approved

Items, prices, pictures, options, opening hours and sold out.

**Example:** Mitu has no more biryani at 2 pm. She marks it sold out, and nobody can order it.

**How to check:** An item marked sold out can't be ordered from that moment.

## REQ-292: Find food easily

**Status:** Later · **Agreed:** Decided

Search by dish, restaurant, price, rating, delivery time and distance. Pathao and Uber have this.

**Example:** Salma types "khichuri". She sees three open places near her, with price and time.

**How to check:** A search shows only restaurants that are open and can deliver to the address.

## REQ-293: Order with choices, notes and allergies

**Status:** Later · **Agreed:** Suggested, then approved

The full price, with delivery and fees, is shown before paying.

**Example:** Salma can't eat nuts. She writes it on the order, and Mitu sees it in red.

**How to check:** The restaurant's screen shows the same choices and notes. The final price matches.

## REQ-294: Restaurant accepts, refuses or sets a cooking time

**Status:** Later · **Agreed:** Suggested, then approved

With no answer in the set time, the order is cancelled and the money returned.

**Example:** Mitu's kitchen is full. She refuses quickly, so Salma can order somewhere else.

**How to check:** An unanswered test order is cancelled and refunded by itself.

## REQ-295: Rules for cancelling an order

**Status:** Later · **Agreed:** Suggested, then approved

Free before cooking starts. After that, the customer sees the charge first.

**Example:** Salma cancels after one minute and pays nothing. After cooking started, she would have seen a charge.

**How to check:** At each stage, the charge shown is the charge taken.

## REQ-296: Check at pickup from the restaurant

**Status:** Later · **Agreed:** Suggested, then approved

Order number, number of bags and a closed bag, confirmed by the courier.

**Example:** Two orders are ready at the same time. The app stops Jamal from taking the wrong bag.

**How to check:** A wrong order number can't be picked up.

## REQ-297: Customer can't be found at delivery

**Status:** Later · **Agreed:** Suggested, then approved

The courier calls, waits a set time and then follows clear steps. The courier is still paid.

**Example:** Jamal is at the door and Salma doesn't answer. After two calls and ten minutes, the app tells him what to do.

**How to check:** The calls, waiting time and place are recorded before the order is closed.

## REQ-298: Missing, wrong or bad food

**Status:** Later · **Agreed:** Decided

The customer sends a picture and chooses what is wrong. A refund for that item or the whole order. Pathao has this.

**Example:** Salma's drink is missing. She taps the item and gets that money back.

**How to check:** A missing drink is refunded without returning the whole order.

## REQ-299: Food safety complaint

**Status:** Later · **Agreed:** Suggested, then approved

When someone gets sick or finds something dangerous. It goes to a trained person at once, and the item can be stopped.

**Example:** Two people get sick from the same dish. Sadia stops the dish and calls Mitu.

**How to check:** A test report hides the item until a person has checked it.

## REQ-300: Reviews only from real orders

**Status:** Later · **Agreed:** Suggested, then approved

For food, restaurant and delivery separately. The restaurant can answer.

**Example:** The food was good but late. Salma gives five stars to the food and three to the delivery.

**How to check:** A user without an order can't review.

## REQ-353: Restaurant is paid when a cooked order is cancelled

**Status:** Later · **Agreed:** Suggested, then approved

If the restaurant isn't at fault, it doesn't carry the loss. The rule says who pays. REQ-295 covers the customer's side.

**Example:** Mitu cooks an order, and the courier's bike breaks down. She is still paid.

**How to check:** Each cancel reason has one clear payer, and the restaurant sees it.

## REQ-355: Show if app prices are higher than in the restaurant

**Status:** Later · **Agreed:** Suggested, then approved

The restaurant says whether its prices are the same. Customers can report a wrong statement.

**Example:** Salma sees "Same price as in the restaurant" and orders without worry.

**How to check:** The total before ordering equals the total paid, and a wrong price statement can be reported.

## REQ-356: Stop the same order being placed twice

**Status:** Later · **Agreed:** Suggested, then approved

Warns about the same order placed minutes ago. A double order is cancelled without a second delivery fee. Also used for shop orders.

**Example:** Salma's screen freezes and she taps again. The app asks, "Order this twice?"

**How to check:** Two identical orders within the set time give a warning.

## REQ-402: Order food for later

**Status:** Later · **Agreed:** Decided

Choose the day and time.

**Example:** Salma orders lunch for 1 pm while she drinks her morning tea.

**How to check:** A test order for tomorrow reaches the kitchen at the right time.

## REQ-403: Collect the food yourself

**Status:** Later · **Agreed:** Decided

Pathao added this. No delivery fee.

**Example:** Salma passes Mitu's restaurant on her way home. She orders in the metro and collects it.

**How to check:** A pickup order isn't offered to couriers.

## REQ-404: Order again, favourites and ideas

**Status:** Later · **Agreed:** Decided

Earlier orders, saved restaurants and suggestions.

**Example:** Salma liked last week's khichuri. She taps "Order again".

**How to check:** An earlier order is repeated in two taps, with today's prices.

## REQ-405: One order for a group

**Status:** Later · **Agreed:** Decided

Friends add their own food to one order, like Uber Eats.

**Example:** Five people in Salma's office order together. Each adds a dish, and one courier brings everything.

**How to check:** Each person's items and share are correct in a test order.

## REQ-406: Notes for the delivery

**Status:** Later · **Agreed:** Decided

Such as leave it at the door or with the guard.

**Example:** Salma's baby is asleep. She writes "Don't ring", and Rana leaves the food at the door.

**How to check:** The courier sees the note before arriving, and a picture shows where it was left.

## REQ-407: A courier only for your order

**Status:** Later · **Agreed:** Decided

Pathao calls it Priority Delivery. The courier carries nothing else and doesn't ride faster.

**Example:** Salma has guests waiting. She pays a little more, and Rana comes straight to her.

**How to check:** A priority order is never joined with another order.

## REQ-408: Restaurants and shops can make offers

**Status:** Later · **Agreed:** Decided

Discounts chosen and paid for by them, with an end date.

**Example:** Mitu gives 10% off on Mondays. Her statement shows what it cost her.

**How to check:** The offer ends on time, and the statement shows who paid for it.

## REQ-438: Order food on a website without the app

**Status:** Later · **Agreed:** Decided

Pathao has this at food.pathao.com. The same account, prices and orders as in the app.

**Example:** Nila's phone has no battery. She orders lunch from her office computer, and Rana brings it.

**How to check:** An order made in a computer browser appears in the app with the same price and live tracking.

## REQ-439: Order from favourite restaurants that are far away

**Status:** Later · **Agreed:** Decided

Pathao calls it Far Away Favorites. Its page couldn't be opened, so its rules are not known. Suggested way: a higher delivery price and a longer time are shown first, and only food that travels well is offered.

**Example:** Salma lives far from Old Dhaka and wants biryani from there. She sees the higher price and the longer time, and then orders.

**How to check:** A far restaurant shows its delivery price and time before the order. Food that doesn't travel well isn't offered.
