# Support and emergency

[All requirement areas](README.md)

## REQ-189: Riders can contact the team for support or help

**Status:** Undeveloped · **Agreed:** Decided

For questions, problems or anything they need.

**Example:** Nila can't find how to change her language. She opens Help, writes one line to the team, and gets an answer in the app.

**How to check:** A test rider's message reaches the team and gets a reply in the app.

## REQ-190: Urgent help after an accident

**Status:** Undeveloped · **Agreed:** Decided

Ambulance, police and other emergency support for a rider who has an accident while riding.

**Example:** Karim falls near Place D and hurts his leg. From one screen he reaches an ambulance, and he can also ask for the police.

**How to check:** A tester reaches the ambulance and police options from one screen.

## REQ-191: Report to the road authority

**Status:** Undeveloped · **Agreed:** Decided

And to any other office that should know. REQ-151 is the team sending serious holes to the city. This one is for riders.

**Example:** Jamal sees an accident caused by a broken road. From the app he reports it to the right road office, with the place and a picture taken after he parked.

**How to check:** A test report shows the right office for that road.

## REQ-196: Emergency button that calls 999

**Status:** Undeveloped · **Agreed:** Decided

Opens the phone's dialler with 999. The screen shows the location to read out. Works without an account. The call is free, but whether the ambulance is free is not confirmed, so the app must not say it is, or say that help is coming. Used after stopping, never while riding. Extends REQ-136. Uber has this.

**Example:** After a crash, Karim stops at the roadside and presses the red emergency button. The phone starts a call to 999, and his exact place is on the screen for him to read out.

**How to check:** With mobile data off, two taps or fewer start the call to a test number, never the real 999.

## REQ-197: "Are you okay?" check after a suspected crash

**Status:** Undeveloped · **Agreed:** Suggested, then approved

A loud countdown with a large "I'm okay" button. With no answer, the app alerts the rider's emergency contacts and the team. Countdown time is configurable. Extends REQ-136. It never calls 999 by itself, because false calls already slow that service.

**Example:** Karim's phone feels a hard hit and then no movement. It asks "Are you okay?" loudly. He doesn't answer for 30 seconds, so his sister gets a message with his place.

**How to check:** A simulated crash with no answer alerts the test contact. Pressing "I'm okay" stops it. False alarms from a dropped phone and a hard pothole are measured.

## REQ-198: Emergency calls and SMS work without internet

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Uses the normal phone network.

**Example:** Karim has no internet on an empty road. The emergency button still makes a normal phone call, and the message to his sister goes by SMS.

**How to check:** With mobile data off, the call starts and the SMS is sent.

## REQ-199: Support tickets

**Status:** Undeveloped · **Agreed:** Suggested, then approved

By chat or call back. Each request has a type, a number, a status and a named person who answers. "I am hurt" always shows 999 first. The app shows the team's real support hours. Extends REQ-126.

**Example:** Nila's question becomes ticket 214. She sees "Being answered", and Sadia sees it in a list, so nobody forgets it.

**How to check:** A ticket can be followed from open to closed, none is left without an owner, and "I am hurt" shows 999 first.

## REQ-200: Show the location in words to read out

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Road, nearest landmark, coordinates and direction, saved for use without internet. The app must not assume 999 can see where the caller is.

**Example:** The 999 operator asks where Karim is. He reads the road name and nearest landmark from his screen, so the ambulance knows where to go.

**How to check:** It shows with no internet, with its accuracy in metres and how old it is.

## REQ-201: Emergency contacts

**Status:** Undeveloped · **Agreed:** Decided

Up to five people, who must agree first. They get the place, the time and a number to call back. Uses SMS when there is no internet. Google Play's rules for sending SMS must be checked first. If they don't allow it, the rider sends a ready-written SMS. On iPhone the rider always presses Send, because Apple doesn't let an app send SMS by itself. Uber has this.

**Example:** Nila doesn't answer after a crash. Her brother gets her location and calls her at once.

**How to check:** A test alert reaches a contact with mobile data off. If it wasn't sent, the app says so clearly.

## REQ-202: Share my live trip

**Status:** Undeveloped · **Agreed:** Decided

Suggested way: The rider chooses who sees it and can stop it at any time. It ends when the trip ends.

**Example:** Nila rides home at night and shares the trip with her sister. When she arrives, the link stops working.

**How to check:** The link stops working after the trip ends.

## REQ-203: Emergency number list checked by the team

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Admin can edit it, and it is saved for use without internet. Each number has a source, opening hours and the date it was last checked. An unchecked number is never shown.

**Example:** Rafi finds that a number has changed. He edits it, and riders see the new one without updating the app.

**How to check:** Every number has a source and a date. A number not checked for 90 days is flagged.

## REQ-204: Team steps for an emergency alert

**Status:** Undeveloped · **Agreed:** Decided

Who answers, how fast, who calls the rider, when the team calls 999, and what is recorded. If nobody is on duty, the app says so. Pathao has this.

**Example:** An alert arrives at 2 am. Rafi calls Karim and gets no answer. He calls Karim's emergency contact, then calls 999 with the location.

**How to check:** A practice alert records every step and its time.

## REQ-205: Accident report the rider can keep or send

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Time, place, pictures, road problem and ticket number. The rider decides who gets it. It never says who was at fault. Close to REQ-151 and REQ-191.

**Example:** After treatment, Karim makes a report with a picture of the hole and its place. He sends it to the city corporation himself.

**How to check:** Nothing is sent until the rider taps send. Other people's faces and plates are blurred.

## REQ-206: Help with government accident aid

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Links to the BRTA Trustee Board application, Form 32, and reminds the rider of the last date. Sources disagree on 30 or 90 days, so riders are told 30 until BRTA confirms.

**Example:** Karim is hurt and doesn't know that aid exists. The app shows him the form and the date to apply by.

**How to check:** The last date shown matches BRTA's current page.

## REQ-207: Correct a wrong place on the map

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Move the pin, choose the right side of the road, or add a landmark. The team checks each correction. Helps REQ-193.

**Example:** A pin is on the wrong side of a divided road. Nila moves it, and Sadia approves the change.

**How to check:** A corrected point is within 10 m of a point measured by hand under open sky.

## REQ-208: Short safety check before a ride

**Status:** Undeveloped · **Agreed:** Decided

Helmet, tyres, brakes, lights, and phone put away. It can be skipped. Adds to the helmet and rain reminders in REQ-038. Uber has this.

**Example:** Karim sees "Check your brakes" before a rainy ride. He tries them and finds that one is weak.

**How to check:** Takes under 10 seconds and never appears while moving.

## REQ-392: Safety line during and after a trip

**Status:** Undeveloped · **Agreed:** Decided

Uber in Bangladesh has a line during the trip and 30 minutes after it. For problems that are not for 999.

**Example:** A rider argues with Salma about the way. She taps the safety button and talks to Sadia.

**How to check:** The line can be reached during a test trip and for 30 minutes afterwards.

## REQ-393: Short safety question after a trip

**Status:** Undeveloped · **Agreed:** Decided

Pathao asks for safety feedback.

**Example:** The app asks Salma if she felt safe. She taps no, and Sadia calls her.

**How to check:** An answer of "not safe" reaches the safety team at once.

## REQ-394: Visit the support office

**Status:** Undeveloped · **Agreed:** Decided

Pathao has places for support and training. Suggested way: book a time in the app. The owner finds the place and people.

**Example:** Jamal's account is suspended. He books 11 am, brings his papers and talks to Rafi.

**How to check:** A booked visit appears for both the user and the staff.

## REQ-395: Message box in the app

**Status:** Undeveloped · **Agreed:** Decided

All news, document messages and support talks in one place, with earlier talks kept.

**Example:** Jamal remembers that support explained a fee. He opens last month's talk and reads it again.

**How to check:** A closed support talk can still be read later.

## REQ-467: Safety checkup with progress

**Status:** Undeveloped · **Agreed:** Decided

Uber shows how many safety steps are done, such as 2 of 5. Suggested way: emergency contacts, trip sharing, trip code, warning sound and phone permissions.

**Example:** Nila sees 2 of 5. She adds her sister as an emergency contact, and it becomes 3 of 5.

**How to check:** Each finished step raises the number, and an open step leads to the right page.

## REQ-498: Emergency alert by shaking the phone, with a loud siren

**Status:** Undeveloped · **Agreed:** New suggestion, not confirmed

Suggested by us, not decided. Odisha Yatri in India has this. After a short countdown that can be stopped, it alerts the chosen contacts and our team. It never calls 999 by itself. Road bumps must not start it, so it is off while riding a bike.

**Example:** Salma feels unsafe in a car. She shakes her phone, the countdown ends, and her brother and the team get her place.

**How to check:** Shaking starts the countdown, and one tap stops it. A recorded ride over bad roads never starts it.

## REQ-499: Sound recording during a trip for safety

**Status:** Undeveloped · **Agreed:** New suggestion, not confirmed

Suggested by us, not decided. Grab, Yango and DiDi have this. Not built before the owner says yes and the law is checked, because it is very private. Both people are told before it starts. The sound is locked, opened only for a report, and deleted after a number of days set by admin. Calls stay unrecorded, see REQ-366.

**Example:** Salma reports that a driver shouted at her. Sadia opens the recording of that trip only, and her name is saved in the record.

**How to check:** Both people see that recording is on. Nobody can open the sound without a report. It is gone after the set days.

## REQ-500: The rider can film the trip with their own phone

**Status:** Undeveloped · **Agreed:** Decided

Uber has this in India. Suggested way: mainly for cars and CNGs, with the phone on a mount. The passenger is told. The video stays locked until it is sent with a report. It is kept apart from the pothole videos.

**Example:** A passenger says Jamal took a wrong road. Jamal sends the locked video of that trip with his answer, and the team can check it.

**How to check:** The passenger is told before filming starts. The video can't be opened or shared outside a report.

## REQ-501: Medical card for a crash

**Status:** Undeveloped · **Agreed:** New suggestion, not confirmed

Suggested by us, not decided. REALRIDER in the United Kingdom has this. The person may add blood group, allergies and medicines. It is optional and saved only on the phone. It shows on the screen after a suspected crash (REQ-197).

**Example:** Karim falls and can't speak. A helper picks up his phone and sees his blood group and his allergy.

**How to check:** After a test crash, the card shows on the screen without internet. The information is never sent to our server.

## REQ-512: A helper that answers riders by voice or text

**Status:** Undeveloped · **Agreed:** New suggestion, not confirmed

Suggested by us, not decided. Grab has this. It answers questions about earnings, packages and rules from our own help pages, and gives the question to a person when it isn't sure. It works only when the rider has stopped. An emergency always shows 999 first.

**Example:** Jamal asks how many kilometres are left in his package. The helper tells him. He asks about a lost bag, and a person takes over.

**How to check:** Twenty test questions get answers that match the help pages. A question that isn't in them goes to a person.

## REQ-514: Secret help signal

**Status:** Undeveloped · **Agreed:** New suggestion, not confirmed

Suggested by us, not decided. Cabify has this for drivers. A person chooses a hidden action on the phone. It tells our team, and the other person sees and hears nothing. For riders and customers. It never calls 999 by itself. Different from REQ-498, which is loud.

**Example:** A passenger threatens Jamal. He uses his hidden action, and Sadia sees the alert and his place. The passenger notices nothing.

**How to check:** The hidden action sends an alert to the team, and the screen looks the same as before. The team sees the place and the trip.
