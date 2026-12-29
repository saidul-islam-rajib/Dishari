# Chat, calls and ratings

[All requirement areas](README.md)

## REQ-364: Chat between customer and rider

**Status:** Undeveloped · **Agreed:** Decided

From the moment a rider accepts. The same for couriers and the people they deliver to.

**Example:** Salma writes, "I am at the blue gate." Jamal reads it when he stops, and finds her.

**How to check:** A message sent on one test phone appears on the other, and is sent later if the internet was off.

## REQ-365: Full chat history from every past ride

**Status:** Undeveloped · **Agreed:** Decided

Both people can open the chat of any earlier ride or delivery and see all of it, with nothing hidden. Pathao doesn't show this. New messages after the ride follow REQ-419.

**Example:** A month ago Jamal wrote where Salma could collect her umbrella. She opens that ride, and the message is still there.

**How to check:** Two test users open a finished trip and both see every message, in order, with the time.

## REQ-366: Calls inside the app

**Status:** Undeveloped · **Agreed:** Decided

Between customer and rider, like Uber. Suggested way: the trip's history shows the time and length of each call. The sound isn't recorded unless the owner decides that and the law allows it.

**Example:** Jamal can't find the gate and calls Salma in the app. Later both see "Call, 5:42 pm, 1 minute" beside the chat.

**How to check:** A test call connects without showing a phone number, and appears in the trip's history.

## REQ-367: People know that chats are saved

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Told before the first message. Staff open a chat only for a complaint or a safety case, and each opening is recorded. If one person closes the account, the other still sees the chat, without the phone number.

**Example:** Salma complains about a rude message. Sadia opens that one chat, and the app records her name and the reason.

**How to check:** A staff member can't open a chat without a case number, and the record shows who opened it.

## REQ-368: Quick messages that need no typing

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Such as "I have arrived" and "I am late". A rider's messages are read aloud or wait until the bike stops. Keeps REQ-122.

**Example:** Jamal is riding when Salma writes. The app waits, and he reads it after he has parked.

**How to check:** While the bike moves, no chat opens on the screen.

## REQ-369: Star ratings with reasons and praise

**Status:** Undeveloped · **Agreed:** Decided

One to five stars from both sides after each trip. A low rating asks why. People can also choose praise. Suggested way: traffic or weather doesn't lower a rider's average.

**Example:** Salma gives Jamal five stars and chooses "Careful rider". He sees the praise on his page.

**How to check:** Both sides can rate a test trip. A low rating caused by traffic doesn't change the average.

## REQ-370: See a rating before the trip

**Status:** Undeveloped · **Agreed:** Decided

Each side sees the other's average. Suggested way: nobody can see who gave which rating.

**Example:** Jamal sees that Salma has 4.9 stars. She sees his 4.8, and both feel safer.

**How to check:** The average appears before pickup, and single ratings have no name.

## REQ-371: Never match me with this person again

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Either side can choose it after a trip, without giving a public reason.

**Example:** Nila felt uncomfortable on a trip. She taps the choice, and that passenger never gets her again.

**How to check:** Two test users with this choice are never matched again.

## REQ-419: Chat stays open after a ride until someone stops it

**Status:** Undeveloped · **Agreed:** Decided

Customers and riders agree to this at sign up. By default both can keep writing after the ride. Either one can stop it at any time. Chat during an active ride always works.

**Example:** Salma finds Jamal's glove a day after the ride and writes to him. Later she wants no more messages, so she stops the chat.

**How to check:** After a test ride both can write. When one stops it, the other can't send anything until they have a new ride together.

## REQ-420: Stopping messages is easy and private

**Status:** Undeveloped · **Agreed:** Suggested, then approved

One tap on "Stop messages" in the chat, for one person or for everyone. It also stops calls. The other person sees no reason. It can be opened again. After a few messages without an answer, no more can be sent.

**Example:** A customer keeps writing to Nila after a ride. She taps "Stop messages", and he can't write or call. The old chat is still there.

**How to check:** One tap stops messages and calls from that person. The limit on unanswered messages works in a test.
