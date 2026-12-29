# Step 3b: sign-up codes the team decides

These ten tasks change sign-up from [step 1](foundation.md), as the owner decided on 29 December 2026: a person signs up with a phone number and gets the code in WhatsApp. SMS and email are also possible, and admins decide everything about these codes on the dashboard (REQ-454).

## Defaults

| Topic | Default |
| --- | --- |
| Ways | WhatsApp, SMS and email are on. A phone call is built but off, and an admin can switch it on. |
| Order | WhatsApp, SMS, email, call. The first way that is on and fits what the person typed is used. The person can choose another one, also when the code doesn't come (REQ-347). |
| What people sign up with | Either a phone number or an email. The first way decides which of the two the app shows first, so it starts with the phone number. |
| Safe settings | One way that reaches a phone number always stays on, because people with an email need it too. Email can't be switched off while it is the only way to sign up. A change that breaks this is refused, also when it undoes an earlier change. |
| Closed ways | Somebody who already has an account can sign in with the number or email on it, even when new accounts need the other one. |
| Email and uploads | An account opened by email confirms a phone number before it can enter a birth date, and without a birth date nothing can be uploaded (REQ-185). Rides will ask for the number in the same way (REQ-248). |
| Email addresses | Capital letters make no difference. Addresses are kept encrypted like phone numbers. |
| Guardians and recovery | Both still use phone numbers only. |
| Next way by itself | Not built. A sender company must first tell us whether a code arrived. |
| Senders | Pretend senders until the owner has a WhatsApp business account, an SMS company and an email sender. Production refuses to start with pretend senders. |

## Tasks

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 1 | WhatsApp first, and an order set by admins | REQ-454 | New order, a way missing from the order, first way off, every way off | A new person gets the code in WhatsApp |
| 2 | Refuse settings that stop sign-up | REQ-454 | Last way, undo, unknown or repeated way, two admins at the same time | The last way can't be switched off |
| 3 | Send codes to an email | REQ-454 | Wrong address, capital letters, email off, a way that doesn't fit | A code reaches an email address |
| 4 | Accounts with an email | REQ-248, 454 | New, known, another phone, somebody else's address, closed way | A person signs up and signs in by email |
| 5 | A phone number before uploads | REQ-185, 248 | Email only, number added, number in use | An email account can upload only after a number is confirmed |
| 6 | Own data, deletion and blocks with an email | REQ-454 | Download, delete, blocked person comes back with the same email | Every copy of the address is found and removed |
| 7 | Sign up on the phone the way admins chose | REQ-347, 454 | Each setting, change of a setting while the page is open, unknown way | The app follows a new setting without an update |
| 8 | Confirm a number on the phone | REQ-185, 248 | No number, wrong code, number in use | An email person adds a number before the first upload |
| 9 | Sign-up page on the dashboard | REQ-452, 454 | Order, last way, refused change, no right to change, keyboard | An admin changes all of this on one page |
| 10 | Checks on the running system | REQ-454 | WhatsApp, then SMS, then email as the first way | Each new sign-up follows the setting |

## Exit check

- [x] A new person gets the code in WhatsApp without changing anything.
- [x] After an admin changes the first way to SMS and later to email, the next sign-up follows it without a new app.
- [x] The last working way can't be switched off.
- [x] An email account can't upload before a phone number is confirmed.
