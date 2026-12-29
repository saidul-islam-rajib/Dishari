# Discounts and company money

[All requirement areas](README.md)

## REQ-485: Discounts for special days

**Status:** Undeveloped · **Agreed:** Decided

Admin gives discounts for events such as New Year, Independence Day and International Mother Language Day. Suggested way: one campaign tool for every discount and free ride. Admin sets the name, event, city, vehicles, dates, daily hours, and a percentage, a fixed amount or free. An event can be saved and used again next year. Admin also sets a total budget, and the campaign stops by itself when the budget is used. Our company pays the discount, so the rider earns the same as on a normal trip. Follows REQ-328.

**Example:** On 21 February, Salma sees 20% off. Her 100 taka ride costs her 80 taka. Jamal still earns the same as on a normal day.

**How to check:** A 20% campaign works only in its city, dates and hours. It stops when the test budget is used. The rider earns the full normal amount.

## REQ-486: Free rides in a chosen city

**Status:** Undeveloped · **Agreed:** Decided

To advertise the app, admin can give free rides to passengers in one city. It lasts at most 30 days and works only in chosen hours, for example 8 am to 6 pm or 9 am to 9 pm. Admin sets the city, days and hours. Suggested way: admin also sets how many free rides a person gets each day, the highest price or distance for one ride, and a total budget. Before booking, the passenger sees "Free" and anything still to pay above the limit. A trip that was booked in time stays free, even if it ends later.

**Example:** Free rides run in Sylhet for 30 days, from 8 am to 6 pm. Salma books at 5:50 pm and arrives at 6:20 pm. She pays nothing.

**How to check:** A ride in the city at 5:55 pm is free with an end time of 6 pm. One booked at 6:05 pm, or in another city, has the normal price. Admin can't set more days than the limit.

## REQ-487: A checked National ID for free rides

**Status:** Undeveloped · **Agreed:** Decided

A passenger needs a passenger profile and a valid National ID to get a free ride. Suggested way: ordinary rides and event discounts don't need it. One National ID works for one passenger account only. The app says why the ID is needed. The picture is kept separate, see REQ-346. A person without a National ID can still take normal rides.

**Example:** Salma wants a free ride. The app asks for her National ID and says why. After it is checked, the free ride appears.

**How to check:** A passenger without a checked ID sees the normal price and how to get the ID checked. The same ID on a second account is refused.

## REQ-488: Our company pays the rider for free and discounted rides

**Status:** Undeveloped · **Agreed:** Decided

The passenger pays nothing for a free ride, and the rider gets the money from our company. Suggested way: before accepting, the rider sees the full normal price, marked as paid by our company. The money goes to the rider's bKash, Nagad or bank account by itself, every day by default. Each trip shows waiting, paid or being checked. The rider never asks the passenger for that money.

**Example:** Jamal takes Salma on a free ride worth 120 taka. She pays nothing. That night 120 taka reaches his bKash account.

**How to check:** After ten free test trips, the rider gets exactly the sum of the ten normal prices, once. Each trip shows its payment status.

## REQ-489: Stop fake free rides

**Status:** Undeveloped · **Agreed:** New suggestion, not confirmed

Our own idea, because free rides paid by the company attract cheating. The trip starts with the pickup code and needs real movement by GPS. There is a limit on how often the same rider and passenger can have a free ride together. One person or one phone can't be both. An unclear trip goes to the team before it is paid, and the rider sees why. Admin can change every limit.

**Example:** Two friends book ten free rides with each other in one day and never move. The app sends the trips to Sadia, and nothing is paid.

**How to check:** A test trip without movement, and a trip where one phone is both rider and passenger, are not paid by themselves. They reach the team.

## REQ-490: One company account for money in and out

**Status:** Undeveloped · **Agreed:** Decided

The admin side has one bank account. All money comes into it, and all payments go out from it. It must be added before paid services or campaigns can start. Suggested way: only roles with permission can add or change it, and a change needs a second admin. Large payments also need a second person, see REQ-339. Every movement is recorded and checked daily, see REQ-329. If there isn't enough money for the coming payments, admin gets a warning early. The owner opens the account. Agents make the app ready to connect.

**Example:** Sadia tries to start free rides, but no company account is added. The app tells her what is missing. After it is added, she can start.

**How to check:** Without a company account, a campaign can't be switched on. Every test payment in and out appears once in the record.

## REQ-491: Card and digital payment are optional for people

**Status:** Undeveloped · **Agreed:** Decided

Customers and riders may add a credit card or another digital payment, but they don't have to. Cash always works for them. Only the company account is required. Suggested way: a rider who wants money from our company adds bKash, Nagad or a bank account at that moment. We never keep the card number. The payment company keeps it and gives us a safe code.

**Example:** Nila never adds a card and pays Jamal in cash. Salma adds her card once and pays with one tap.

**How to check:** A customer and a rider without any digital payment can finish a cash trip. A search of our database finds no card number.

## REQ-492: A full day of free rides for 5,000 points

**Status:** Undeveloped · **Agreed:** Decided

A customer can use 5,000 points for one full day (24 hours) of free rides. Our company pays the riders for these rides, see REQ-488. Suggested way: the customer chooses when the 24 hours start and confirms it first. The app shows the time left. A ride booked in time stays free, even if it ends later. Free rides earn no points. The checks in REQ-489 cover these rides too. Admin can change the 5,000, and can set the highest price for one ride and for the whole day, so the cost has a limit. The customer sees these limits before using the points.

**Example:** Salma has 5,200 points. On Friday at 9 am she starts her free day and visits her family. She pays nothing until 9 am on Saturday. She has 200 points left, and each rider is paid by the company.

**How to check:** With 4,999 points the free day can't be started. With 5,000 it starts once, takes exactly 5,000 points and ends after 24 hours. Each rider gets the full normal price.

## REQ-493: Riders earn points for kilometres and get money for them

**Status:** Undeveloped · **Agreed:** Decided

A rider gets 1 point for every 50 kilometres ridden. 100,000 points give 10,000 taka or more. Every number is an admin setting. The message first says "rider" and then "customer", so we read it as the rider's reward. At these numbers a rider needs 5,000,000 km. The owner was told this on 29 December and chose to keep them. Admin can change them later. Suggested way: only kilometres with a passenger count, checked by GPS. The money goes out like other rider payments, see REQ-488. Points never depend on speed or on finishing a trip quickly, see REQ-282.

**Example:** Jamal carries passengers for 50 km in two days and gets 1 point. He sees his points, and how many he still needs for the money, on his earnings page.

**How to check:** With test settings of 1 point for 50 km and 10 points for 100 taka, a rider with 500 km gets 10 points and 100 taka, once. Changing a number needs no new app version.

## REQ-510: A fixed top price on a regular route

**Status:** Undeveloped · **Agreed:** New suggestion, not confirmed

Suggested by us, not decided. Lyft has this and calls it Price Lock. For a small monthly fee, the customer never pays more than a set price on one route in one chosen hour. Admin sets every number. The rider still earns the normal price.

**Example:** Salma goes to her office at 9 am every day. Rain makes rides more expensive, but she still pays her fixed 120 taka.

**How to check:** In the chosen hour, a ride above the top price costs the top price. Outside it, the normal price is used. The rider is paid in full.
