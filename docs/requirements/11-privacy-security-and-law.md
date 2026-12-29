# Privacy, security and law

[All requirement areas](README.md)

## REQ-118: Privacy, security and rider safety come first

**Status:** Undeveloped · **Agreed:** Decided

The first priority for the whole project.

**Example:** A new feature would work better if it kept every rider's full travel history. The team says no, because privacy comes first.

**How to check:** A privacy and security review passes before launch.

## REQ-119: Blur faces and number plates

**Status:** Undeveloped · **Agreed:** Decided

Before anyone else sees a picture or video.

**Example:** A video shows a man on a CNG and its number plate. Before Sadia opens it, his face and the plate are blurred.

**How to check:** In a test set, no readable face or plate remains.

## REQ-120: Configurable deletion of video

**Status:** Undeveloped · **Agreed:** Decided

30 days by default. May be 15 days or never.

**Example:** A video is saved on 1 March with the 30-day setting, so it is gone by 31 March. If the owner changes it to 15 days, it goes sooner.

**How to check:** Video disappears after the set time.

## REQ-121: Ask for consent before collecting location

**Status:** Undeveloped · **Agreed:** Default, no change asked

Clear, and can be withdrawn. Needed under the data protection law.

**Example:** Karim opens the app for the first time. It asks if it may use his location and why. He says no, and nothing is collected.

**How to check:** Nothing is collected before a yes, and it stops after a no.

## REQ-122: No touching the phone while riding

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Section 49 of the Road Transport Act 2018 bans phone use while driving.

**Example:** Karim starts his ride, puts the phone in his pocket and doesn't touch it until he parks. The app never asks him anything on the way.

**How to check:** No ride needs a tap between start and parking.

## REQ-123: Legal check before launch

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Ask BRTA or a lawyer about automatic warnings and earphones. The owner arranges the lawyer. Agents prepare the app side.

**Example:** Before launch, the owner asks BRTA whether a rider may use automatic voice warnings and an earphone. The written answer is kept.

**How to check:** A written answer is on file.

## REQ-124: Rules for filming

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Fixed mount only, no restricted places, and ask who owns the road about permission.

**Example:** Karim wants to film with the phone in his hand. The rules say to use a fixed mount and not to film restricted places.

**How to check:** The rules are shown before the first recording.

## REQ-125: Tell riders the app's limits

**Status:** Undeveloped · **Agreed:** Suggested, then approved

It lowers the risk but can't prevent every crash. Silence doesn't mean a safe road.

**Example:** A new hole appeared an hour ago and nobody has reported it. Karim was told at the start that silence doesn't mean a safe road, so he still watches ahead.

**How to check:** Shown at first start and must be accepted.

## REQ-126: Someone handles complaints

**Status:** Undeveloped · **Agreed:** Suggested, then approved

The owner first, the review team later.

**Example:** Karim falls at a hole the app missed and sends a complaint. It reaches the owner by name, and Karim gets an answer.

**How to check:** A complaint sent from the app reaches the named person.

## REQ-175: Follow Bangladesh government rules and ethics in everything

**Status:** Undeveloped · **Agreed:** Decided

Applies to every requirement. Laws to check first: Personal Data Protection Act 2026, the cyber security law and its 2026 amendment, Pornography Control Act 2012, and Road Transport Act 2018. A lawyer should confirm.

**Example:** Before a new feature is built, the Compliance agent checks which laws and ethics rules touch it, and writes the answer beside the requirement.

**How to check:** Each requirement touched by a law has a written compliance answer.

## REQ-245: Plan for a data leak

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Who acts, how fast, and how riders and the government are told.

**Example:** A staff laptop is stolen. Rafi follows the plan, locks the account, and the affected riders are told.

**How to check:** A practice leak is handled by the plan, with every step and time recorded.

## REQ-346: Keep identity papers separate from everything else

**Status:** Undeveloped · **Agreed:** Suggested, then approved

National ID, licence and face pictures are in their own locked place. The rest of the app sees only "checked" or "not checked". They are deleted when the law no longer needs them. Extends REQ-144.

**Example:** A thief gets into the food orders. There are no ID pictures there to steal.

**How to check:** A login to any other part of the system can't read identity papers.

## REQ-347: Stop large copies of user data

**Status:** Undeveloped · **Agreed:** Suggested, then approved

A limit, an alarm and an automatic stop when a person or program reads far more records than normal. REQ-183 covers staff. This one also covers programs and stolen keys.

**Example:** At 3 am a stolen key starts copying all customers. It is stopped after a small number, and the team is called.

**How to check:** A test copy of many records is stopped, and an alert comes within one minute.

## REQ-348: Ask only for the phone access that is needed

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Never read SMS or the whole contact list. Each request says why, and a "no" doesn't break other services.

**Example:** Nila adds her brother as an emergency contact. The app sees his number, not her whole list.

**How to check:** The app's permission list has no SMS reading and no full contacts access.

## REQ-349: Help users spot fake messages

**Status:** Undeveloped · **Agreed:** Suggested, then approved

A page shows every real message from the team. The app says that staff never ask for a PIN or code. One tap reports a fake.

**Example:** Someone calls Karim and asks for his code. He checks the app, sees that the team didn't call, and reports it.

**How to check:** A real message appears on the page, and a test fake doesn't.
