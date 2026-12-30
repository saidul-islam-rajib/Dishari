# Step 7a: money in, money out and the money book

Rides decides what a trip costs. This part builds the service Payments, which books and moves the money, with its pages on both phones and on the dashboard. It runs beside the ride work and meets it only through messages. The design is in [Money flows](architecture/money.md). One commit for each task, pushed ten at a time.

## Defaults

| Topic | Default |
| --- | --- |
| Real money | None. A pretend payment company plays every answer: paid, refused, late, twice and silent. A real one is added later behind the same interface (REQ-215, 343). |
| Amounts | A whole number of paisa. No number with a decimal point anywhere (REQ-329). |
| Money book | Every movement is one booking whose lines add up to zero. A booking is never changed or deleted. A mistake is put right with a second booking. |
| Orders, not rides | Payments knows an order number and a kind, never what a ride is. Food or parcels can use it later without a change. |
| Who says the price | Only the service that sold something, through Kafka. A phone names the charge it wants to pay and never an amount. So no call between services is needed, and a phone can't invent a price. |
| Paying | The person chooses a way: bKash, Nagad, card, or a bank transfer by hand. Ways are a list in [pay-ways.json](../config/pay-ways.json), and admins switch each one on or off (REQ-350, 483). |
| No answer | The state stays "waiting". Payments asks the company again, each time after a longer pause, and the person is never asked to pay again meanwhile (REQ-325). |
| Paid twice | The second payment goes back by itself (REQ-483). |
| Cards | The payment company keeps the number. We keep its safe code, locked, and the last four digits, only if the person asked for it (REQ-491). |
| Cash | Always works, without any account. Our cut from a cash trip becomes money the rider owes. At the limit, cash trips stop until the rider pays (REQ-285). First limit: Tk 500. |
| Payout | Every day by itself, and on request. Fees owed are taken off first. From Tk 50, so that charges don't eat small amounts (REQ-286, 488). |
| One payout at a time | While one is on its way or waits for approval, the next one waits too. If the number refuses the money, or a second person stops the payout, the money goes back and the person has to add another number. |
| Where to get money | The rider adds bKash, Nagad or a bank account when there is money to get, and not before. The number is locked with a key of its own. A new number waits 24 hours before money goes there, and the owner is told, so a stolen phone can't empty an account. |
| Two people | From Tk 5,000 a refund or a payout needs a second person. Nobody approves what they asked for (REQ-339). |
| Refund | Goes back the way it was paid. For cash, or if the payment company refuses, it goes to the place where the person gets money (REQ-332). A rider keeps what a finished trip earned, and the company pays the refund. A bank transfer is sent back by hand, and its line in the bank list proves it. |
| Fines | Rides decides who is fined and which trip takes a fine. A customer pays it with the next trip, on its own line. If that trip is paid in cash, the rider who took the money owes it to us, and the person who lost time gets the share. A rider's fine is taken off the next payout, after fees owed, the oldest first and only as a whole. If a trip names a fine that was taken before, the customer gets that money back. Each fine is booked once by its number (REQ-287). |
| Order not paid yet | `OrderFinished` counts only when the money is there. Until then it waits. What was paid above the final price goes back by itself, also when a trip ended in cash after all. |
| Unusual trip | Its money stays "being checked" until the team has decided. The rider sees the reason (REQ-489). |
| Company account | One in use. Added or changed by one admin, approved by another, then tested with Tk 1. Without it, cash trips work and everything else stays closed (REQ-490). |
| Daily check | At 6 in the morning for the day before. The book, the list of the company and the list of the bank must agree. Every difference is a row that a person closes with a reason (REQ-329). |
| Bank transfer by hand | For orders that can wait: packages, price locks, school plans and fees owed. The person gets a code of 11 letters with a check letter, so a typing mistake is noticed. We wait five days. Another way to pay stays open meanwhile, and money that comes later or twice goes back. |
| Bank list | The team uploads the bank's file, whose headings are described in [bank-list.json](../config/bank-list.json). A line is used once, by its bank number. A line with a known code pays by itself; the others wait for a person. A broken file saves nothing. |
| Ways to get money | The server names the ways and the fields each one needs, so a new way needs no new app. |
| A try that failed | The page says so at once and the person can try again. Until then the state stays "waiting". |
| Receipts and statements | The phone shows them and shares them as an HTML file, which every phone can open and print. |
| Closed account | Papers and numbers go. The bookings stay for the years the law asks for, 6 at first, and the person is told before closing (REQ-341). Money still owed is paid out before the number is deleted, also a small amount. We wait at most 60 days for it. After the years, bank texts, last digits and reasons are deleted, and a booking names only a number that belongs to nobody any more. |

Every number is a setting.

## Messages

| Message | Topic | Sent by | Holds |
| --- | --- | --- | --- |
| `ChargeWanted` | orders.events | Rides, later others | Kind and number of the order, who pays, amount, ways allowed, last moment |
| `ChargeWithdrawn` | orders.events | Rides, later others | Kind and number, who no longer has to pay. Money that came anyway goes back |
| `OrderFinished` | orders.events | Rides, later others | Kind and number, who earned, how it was paid, the frozen parts, waits for a check or not |
| `OrderCleared`, `OrderRefused` | orders.events | Rides, later others | Kind and number, decision |
| `RewardGiven` | orders.events | Rides, later others | Number, who gets it, amount |
| `EarnerFined`, `EarnerFineRemoved` | orders.events | Rides, later others | Number of the fine, who earns, amount |
| `ChargeSettled`, `ChargeRefused` | payments.events | Payments | Order, charge, amount, way |
| `RefundFinished` | payments.events | Payments | Order, amount |
| `CompanyAccountChanged` | payments.events | Payments | Ready or not, a version |
| `CompanyMoneyLow` | payments.events | Payments | Low or not, a version |
| `FeeDebtChanged` | payments.events | Payments | Rider, over the limit or not, a version |
| `EarnerFineTaken` | payments.events | Payments | Fine, who earns, amount, once it is really taken |
| `PayoutPlaceAdded` | payments.events | Payments | Person, way, last digits, from when it is used. Talk tells the owner |
| `PayoutFinished` | payments.events | Payments | Rider, payout, sent or refused |

`orders.events` has its own small contract project, so a service that sells something never needs to know Payments. Rides keeps `TripFinished` for all that has nothing to do with money.

## Tasks

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 1 | Service Payments with its settings, rights, database and place in the deploy files | REQ-215, 337 | Starts empty, wrong settings | It answers in containers, on the PC and behind the gateway |
| 2 | Money book: accounts, bookings, lines | REQ-329 | Lines that don't add up, the same booking twice, two at once, huge amounts | The database itself refuses a wrong booking |
| 3 | Company account with two admins and a test payment | REQ-490 | Same person twice, two approve at once, change while money is on its way, failed test | Without it, nothing but cash works |
| 4 | Payment company behind one interface, and the pretend one | REQ-215, 343 | Late, twice, silent, wrong amount, unknown number | Every answer can be played in a test and by hand |
| 5 | Charges: open, pay, wait, settle, expire | REQ-215, 325, 350, 483 | Notice twice, no notice, paid after the end, paid twice, way switched off, somebody else's charge | One order is charged once, whatever happens |
| 6 | Bank transfer by hand and the bank's list | REQ-483 | Wrong reference, less or more money, a line twice, a broken file | A line pays one charge |
| 7 | Saved cards | REQ-491 | Without consent, removed card, closed account | A search of the database finds no card number |
| 8 | Finished orders: what the company owes and what the rider owes | REQ-284, 285, 488 | Cash, digital, free, partly free, tip, cut and package, order twice, waiting for a check | The examples of the design come out exactly |
| 8a | Fines of customers and riders, their share and a fine that was wrong | REQ-287 | Same fine in two trips, cash, free trip, removed before and after it was taken | A fine of Tk 20 is taken once and its share arrives once |
| 9 | Fees owed, their limit and paying them | REQ-285 | Exactly the limit, paying more, two payments at once | Stops at the limit and opens right after payment |
| 10 | Where a person gets money | REQ-286, 332, 491 | Wrong number, new number, two at once | The number is readable only for the payout |
| 11 | Payouts: daily, on request, second person, refused, silent | REQ-286, 339, 488 | Two runs together, crash in the middle, refused, no answer, below the least amount, number changed | Nothing is paid twice, nothing is lost |
| 12 | Refunds with a second person | REQ-332, 339 | More than was paid, twice, cash, refused by the company, account closed | Goes to the person who paid, once |
| 13 | Daily check of the three lists, early warning when money runs low | REQ-329, 490 | Error of 1 paisa, missing line, line too much, day without payments | A planted error is found the same day |
| 14 | Earnings, statements and receipts | REQ-274, 284, 401 | Day border in Dhaka, week, month, year, empty, trip being checked | The page equals the sum of the payouts |
| 15 | Money of a closed account, own data | REQ-341 | Money still owed, open charge, after the years | Nothing personal stays longer than needed |
| 16 | Dashboard: company account, charges, refunds, payouts, daily check, bank list | REQ-329, 339, 483, 490 | Without the right, empty, second person, small screen | Two people do a whole day's work on it |
| 17 | Phones: pay, waiting, saved cards, receipts | REQ-215, 325, 491 | Back from the company's page, no internet, screen reader | A test charge is paid on both phones |
| 18 | Phones: earnings, fees owed, where to get money, payouts, statement | REQ-284, 285, 286, 401 | Refused payout, being checked, nothing earned | A rider understands every taka |
| 19 | A whole day in containers | REQ-329, 343 | Restart in the middle of a payment, restored backup | The payout, the refund and the fees come out exactly and every booking adds up to zero |

## Waits for others

- Price, discount, cut, packages, campaigns, points and splitting with friends belong to Rides (REQ-212, 373, 450, 482, 485, 486, 492, 493).
- The payment company, its contract and its keys come from the owner before the launch.
- How long the law keeps these records, and the tax rules, must be checked before the launch.
