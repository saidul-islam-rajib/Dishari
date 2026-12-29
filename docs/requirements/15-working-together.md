# Working together

[All requirement areas](README.md)

## REQ-162: Every requirement has a short story or example

**Status:** Undeveloped · **Agreed:** Decided

So that any agent understands it without reading the chat. New requirements get one too.

**Example:** A new tester agent has never seen the chat with the owner. It reads the story of Karim and the hole at Place C, and knows what to test.

**How to check:** No row in this list has an empty story.

## REQ-163: All agents handshake on every change and thank each other for good work

**Status:** Undeveloped · **Agreed:** Decided

Each agent can see what is developed, what is not working and what needs a fix.

**Example:** The developer agent finishes the beep and sets it to "Ready to test". The tester finds it silent in a bag and sets "Needs fix" with the reason. The developer reads that note first and fixes it.

**How to check:** Every new decision has a row in the shared log. Each agent has marked it as seen, done or not needed.

## REQ-164: Many agents, each with one role and a clear name

**Status:** Undeveloped · **Agreed:** Decided

Roles: Requirement, Manager, Planner, Architect, Designer, Compliance, Developer, Model, Tester and Operations. None has started except Requirement.

**Example:** The owner sees "Tester" beside a requirement and knows at once which agent has it.

**How to check:** Each agent has one role and a clear name.

## REQ-165: Manager agent takes approval for finished work

**Status:** Undeveloped · **Agreed:** Decided

One agent manages the others. When work has passed its test, it asks the owner for approval before the requirement counts as done. Read as: the owner gives the approval.

**Example:** The tester passes "one warning per hole". The Manager agent shows the owner the test result and asks, "Is this done?" The owner says yes, and it becomes Developed.

**How to check:** No requirement is Developed without a test result and an approval in its handoff note.

## REQ-166: Operations agent collects and shares live problems

**Status:** Undeveloped · **Agreed:** Decided

One agent collects problems and improvement ideas from live testing and the live app, and tells the other agents.

**Example:** Karim's app is silent at Place C during a live test. The Operations agent finds the matching requirement, sets it to Needs fix with the place and time, and tells the developer agent.

**How to check:** A problem reported in a test ride appears on the right requirement with its reason.

## REQ-167: Developer agents fix live problems automatically

**Status:** Undeveloped · **Agreed:** Decided

They start a quick fix when a live problem is reported, without waiting to be asked.

**Example:** At 2:00 am The Operations agent reports that vibration has stopped working. The Developer agent starts the fix at once, and it is ready to test by morning.

**How to check:** A reported test problem moves to In development without a person asking.

## REQ-168: A quick fix is tested and approved before riders get it

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Building the fix is automatic. Sending it to riders is not, because a rushed fix could break warnings. A dangerous warning type can be switched off while waiting.

**Example:** A quick fix cures the silent phone but makes warnings come late. The tester catches it, so no rider ever gets it.

**How to check:** No fix reaches riders without a passed test and an approval.

## REQ-246: Backup person to approve urgent fixes

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Approves only when the owner can't be reached. The owner chooses who it is.

**Example:** Warnings break at night while the owner is asleep. The backup person checks the tested fix and approves it.

**How to check:** With the owner marked as away, an urgent test fix goes to the backup person and is recorded.

## REQ-247: Dishari is the working name

**Status:** In development · **Agreed:** Decided

It may still change.

**Example:** A designer agent puts "Dishari" on the first screen, in one place that is easy to change.

**How to check:** The place for the name is easy to change.
