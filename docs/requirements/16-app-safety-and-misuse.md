# App safety and misuse

[All requirement areas](README.md)

## REQ-169: Block users who misuse the app

**Status:** Ready to test · **Agreed:** Decided

For fraud or other serious misuse. A block stops reports, pictures and videos from that user.

**Example:** Someone adds ten false holes in one week, even after a warning. The team blocks the account, and nothing more can be sent from it.

**How to check:** A blocked test user can't send anything.

## REQ-170: Suspend users or features for a time

**Status:** Ready to test · **Agreed:** Decided

A temporary stop for a user, or only for some things such as uploads.

**Example:** Jamal sends 60 blurry pictures in one evening. The team suspends his uploads for three days, not forever. On day four they work again by themselves.

**How to check:** A 1-hour test suspension starts and ends by itself.

## REQ-171: Block or hide pictures, videos and other content

**Status:** Ready to test · **Agreed:** Decided

The team can hide one item without blocking the user.

**Example:** A picture shows an injured person's face. Sadia hides it at once. The hole report stays, but nobody sees the picture.

**How to check:** A hidden picture disappears for everyone who could see it.

## REQ-172: Stop improper pictures and videos

**Status:** Ready to test · **Agreed:** Decided

Users may upload things nobody should see.

**Example:** Someone uploads an indecent picture instead of a hole. The system finds it, keeps it away from riders and staff screens, and flags the account.

**How to check:** A safe test set of unwanted pictures never reaches riders or the normal review queue.

## REQ-173: Stop uploads meant to fill the storage

**Status:** Ready to test · **Agreed:** Decided

Includes repeated, very large and useless files.

**Example:** A person writes a script that uploads the same long video 5,000 times. The uploads are refused after the first few, and the storage stays free for real reports.

**How to check:** A script sending the same file many times is refused.

## REQ-174: Stop unnecessary requests

**Status:** In development · **Agreed:** Decided

Protects the server from people or programs that send too many.

**Example:** One phone sends 200 requests a second. The server slows and then refuses that phone, while Karim's warnings stay fast.

**How to check:** One phone flooding the server doesn't slow warnings for others.

## REQ-176: Fair steps before a block

**Status:** Ready to test · **Agreed:** Suggested, then approved

Warning, upload limit, temporary suspension, then block. Very serious misuse can be blocked at once. The steps are configurable.

**Example:** Jamal's first bad report gets a friendly warning. The second limits his uploads. The third suspends him for a week. Only after that is he blocked.

**How to check:** A test user moves through each step in order.

## REQ-177: Every action has a reason, an end date and a record

**Status:** Ready to test · **Agreed:** Suggested, then approved

Shows who did it and when. A permanent block has no end date, but still has a reason.

**Example:** The owner opens a suspended account and sees who suspended it, why, when, and that it ends on Friday.

**How to check:** No block or suspension can be saved without a reason.

## REQ-178: Users can ask for a review of a block

**Status:** Ready to test · **Agreed:** Suggested, then approved

A different team member decides.

**Example:** Nila is suspended by mistake. She taps "Ask for a review" and explains. A different team member looks at it and lifts the suspension.

**How to check:** An appeal reaches someone other than the person who blocked.

## REQ-179: Blocked users still get safety warnings

**Status:** Ready to test · **Agreed:** Suggested, then approved

They lose reporting and uploads only.

**Example:** Jamal is blocked from sending reports. He rides towards a deep hole and still hears "Pothole ahead, slow down", because his life matters too.

**How to check:** A blocked phone still warns at a saved hole.

## REQ-180: Every upload is checked and hidden until it passes

**Status:** In development · **Agreed:** Suggested, then approved

Applies to pictures and videos from riders.

**Example:** Karim uploads a picture. Nobody else can see it yet. The system checks it, blurs a face, and only then does it reach Sadia's queue.

**How to check:** A new upload can't be seen by others before the check.

## REQ-181: Limits on uploads and requests for each user

**Status:** Ready to test · **Agreed:** Suggested, then approved

Number, size and length. All configurable by admin.

**Example:** The limit is 20 pictures a day. Karim sends his 21st and sees "You can send more tomorrow". The owner later raises the limit to 30 on the admin page.

**How to check:** Going over each limit is refused with a clear message.

## REQ-182: Pause uploads before the storage is full

**Status:** Ready to test · **Agreed:** Suggested, then approved

Alerts come first. Warnings and simple hole reports keep working.

**Example:** Storage reaches 80% and the owner gets an alert. At 95% new videos stop, but Karim can still report a hole without a picture, and warnings still work.

**How to check:** With test storage at the limit, uploads pause and warnings continue.

## REQ-183: Staff misuse is recorded and stopped

**Status:** Ready to test · **Agreed:** Suggested, then approved

Staff see only what their role needs, and their actions are logged.

**Example:** A staff member opens hundreds of riders' pictures without a reason. The system records it, alerts the owner, and the account's access is stopped.

**How to check:** Unusual viewing by a test staff account sends an alert.

## REQ-184: Suspected illegal content is locked away

**Status:** In development · **Agreed:** Suggested, then approved

Staff can't open or share it. The owner follows a legal process agreed with a lawyer, and doesn't simply delete it.

**Example:** A picture may show a crime against a child. It is locked at once, no staff member can open or share it, and the owner follows the legal steps with a lawyer.

**How to check:** A locked test item can't be opened by any staff role.

## REQ-185: Uploads need a verified phone number, warnings don't

**Status:** Ready to test · **Agreed:** Suggested, then approved

REQ-109 lets riders use the app without registering, and that stays true for warnings.

**Example:** Karim installs the app and gets warnings straight away without a phone number. When he wants to send his first picture, he confirms his number with a code.

**How to check:** Without a number, warnings work and uploads ask for one.

## REQ-186: Blocked users can't return by reinstalling

**Status:** Ready to test · **Agreed:** Suggested, then approved

The random install ID changes after a reinstall, so a block needs the verified phone number too.

**Example:** A blocked person deletes the app and installs it again. When they try to upload, their phone number is still blocked.

**How to check:** A blocked test user reinstalls and still can't upload.

## REQ-187: Under 18s need a guardian's consent

**Status:** Ready to test · **Agreed:** Suggested, then approved

The Personal Data Protection Act 2026 treats anyone under 18 as a child.

**Example:** A 16-year-old wants to send videos. The app asks for a parent's or guardian's consent first.

**How to check:** An under-18 test user can't share data before guardian consent.

## REQ-188: Recheck old reports from a blocked user

**Status:** Ready to test · **Agreed:** Suggested, then approved

False holes they helped to add must not stay.

**Example:** An account is blocked for false reports. The app lists the 14 holes it helped to add, and the team checks them again.

**How to check:** Blocking for fraud lists every hole that used the user's reports.
