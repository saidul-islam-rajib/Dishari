# Admin and team

[All requirement areas](README.md)

## REQ-100: Web admin dashboard

**Status:** Ready to test · **Agreed:** Decided

A private website for admin and staff to run the whole system. It opens in a computer browser, with nothing to install. One of the three parts we build: Android app, iPhone app and web admin dashboard.

**Example:** The owner opens a private website, logs in and sees new reports, live holes and settings. Karim, a normal rider, can't open it.

**How to check:** It opens in a normal computer browser, and only authorised staff can sign in.

## REQ-101: Everything important is configurable

**Status:** In development · **Agreed:** Decided

Changes must apply correctly and easily.

**Example:** The owner changes the number of riders needed from 3 to 4 on the admin page. Phones follow the new rule without a new app version.

**How to check:** Each setting can be changed without a new app version, and riders get it.

## REQ-102: Safe limits, change history and undo for settings

**Status:** In development · **Agreed:** Suggested, then approved

Each setting has a safe default.

**Example:** Someone types 5 m as the warning distance by mistake. The page refuses it, because 5 m is dangerous. Any other change can be undone.

**How to check:** An unsafe value is refused, and any change can be undone.

## REQ-103: Roles and permissions

**Status:** In development · **Agreed:** Decided

Add, edit and delete roles, and choose what each can do.

**Example:** The owner creates a role called "Night reviewer" that can approve holes but not change settings. Later they delete the role.

**How to check:** A new role can do only its chosen actions.

## REQ-104: Team of about 100 people, 24/7

**Status:** In development · **Agreed:** Decided

Support staff who review reports. Starts with the owner only.

**Example:** At 3:00 am, 30 staff are reviewing reports while 70 are off work. The page stays fast, and nobody waits for the morning.

**How to check:** 100 staff accounts can work at the same time in a load test.

## REQ-105: Shared review queue

**Status:** Ready to test · **Agreed:** Suggested, then approved

Two people never get the same report. Serious holes and busy roads come first.

**Example:** Sadia opens a report. Rafi, working at the same time, gets the next one, not the same one. A serious hole on a busy road comes first.

**How to check:** Two reviewers working together never see the same item.

## REQ-106: Record who approved what

**Status:** Ready to test · **Agreed:** Suggested, then approved

Name and time are saved, and approvals can be undone. A second person rechecks a small sample.

**Example:** A wrong hole went live. The owner sees that Rafi approved it at 2:14 pm, undoes it and talks with Rafi.

**How to check:** Every live hole shows its approver.

## REQ-423: Admin and staff add potholes in the dashboard

**Status:** Ready to test · **Agreed:** Decided

At any time, by staff whose role allows it. The hole goes live at once, as in REQ-043. Suggested way: put a pin on the map, then add the type, size, a picture and where the information came from. A hole added from the office shows "not visited" until someone proves a visit in the phone app, as in REQ-045 and REQ-046.

**Example:** A rider phones Sadia about a new hole near Place D. She puts a pin on the dashboard map and adds the picture. Karim is warned that evening, and the hole shows "not visited".

**How to check:** A hole added in the dashboard gives a warning on a test phone and shows who added it and when. It can't be marked "visited" from the dashboard. A role without permission can't add one.
