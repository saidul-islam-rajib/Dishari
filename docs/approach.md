# Approach

This page says how we plan to solve the problem. Each idea links to a requirement number. The full text is in [Requirements](requirements/README.md).

## The main loop

```mermaid
flowchart LR
    A[Collect<br/>video, movement, reports] --> B[Detect<br/>pothole model]
    B --> C[Review<br/>by a person]
    C --> D[Map<br/>place, type, history]
    D --> E[Warn<br/>200 to 400 m ahead]
    E --> F[Learn<br/>wrong and missed warnings]
    F --> A
```

## 1. Collect

- Staff ride with the same app at about 40 km/h, with the phone on a mount that sees the road (REQ-427).
- They collect only by day and in dry weather, because rain and darkness blur the pictures (REQ-429). Riders still get warnings at night and in rain, from the saved map.
- Riders can report by hand after stopping, or send short clips. Passengers can report while moving (REQ-050, 113, 129).
- Phone movement supports video but never replaces it (REQ-057, 058).
- All pothole pictures and locations are our own. We use no public pothole data (REQ-080).

## 2. Detect

- Compare at least two of the best current models on our own pictures, and keep the winner (REQ-445).
- Follow each hole through many video frames, so one shadow or blurred picture doesn't decide the answer (REQ-446).
- Teach the model lookalikes such as shadows, oil, tar, leaves and drain covers (REQ-087).
- When the model is unsure, save a "possible hole" for a person and warn nobody (REQ-016, 085).

### What counts as a pothole

We follow the Roads and Highways Department (RHD) meaning: a hole where the road has lost its surface and base material. A broken road edge is a separate type (REQ-033, 091).

The LGED sizes for paved rural roads are a guide, not a rule for Dhaka:

| Level | Depth | Width |
| --- | --- | --- |
| Minor | Under 50 mm | Under 300 mm |
| Moderate | 50 to 100 mm | 300 to 500 mm |
| Severe | Over 100 mm | Over 500 mm |

Sources: [RHD Road Condition Survey Manual, 2001, section 4.2](https://rhd.gov.bd/Documents/ConvDocs/Road%20Condition%20Survey%20Manual.pdf) and [LGED guideline, June 2025, page 29](https://roadsforwater.org/wp-content/uploads/2025/08/Final-GUIDELINE-_18.06.2025-1.pdf).

The review team decides which holes are dangerous. Only those warn riders (REQ-018).

## 3. Review and map

- Manual review is **on** from the start for holes found by the model, by riders and by trusted riders (REQ-428).
- A hole that staff add by hand goes live at once, because a person has already checked it.
- If admin turns review off later, three different riders reporting the same hole add it automatically (REQ-039). Three reports from one rider always go to the team (REQ-040).
- Each hole shows how it was confirmed: visited, rider confirmed, or approved from evidence (REQ-047).
- Holes and pictures stay in our own database and appear only on our own map (REQ-432).

## 4. Warn

- The phone decides when to warn, using saved holes. It doesn't wait for the server (REQ-093).
- Voice is the default. Riders can choose voice, text, vibration or several together (REQ-009).
- One warning for each hole, for the rider's direction only (REQ-005, 006).
- Only for the rider's own lane, when the phone is sure of it (REQ-004). When it isn't sure, it warns for every lane on the rider's side. That last rule is a suggestion that waits for the owner (REQ-479).
- The most serious danger is announced first (REQ-232).
- If GPS or warnings stop, the rider is told (REQ-231).

### Warning distance

The defaults are 200 m at 40 km/h, 300 m at 50 km/h, and 400 m at 60 km/h or in rain, fog or at night (REQ-003). Admin can change them.

This formula shows why the distance must grow with speed:

$$d = e + v\,(t_s + t_r) + \frac{v^2 - u^2}{2a}$$

Here $e$ is the GPS error, $v$ the current speed, $u$ the safe speed at the hole, $t_s$ the app's delay, $t_r$ the rider's reaction time and $a$ the slowdown.

With example values of $e$ = 10 m, $t_s$ = 1 s, $t_r$ = 2 s and $u$ = 20 km/h, the defaults need a slowdown of less than 0.4 m/s² at all three speeds, which is very gentle. These values are assumptions. Real rides must measure them.

## 5. Learn

- Riders can mark a wrong warning with one tap after the ride (REQ-150).
- The team sees correct, wrong and missed warnings every week (REQ-149).
- A new model goes live only if it is better, and the old one can return with one tap (REQ-090).

## Mathematics and accuracy

We aim for higher accuracy than the best models available today (REQ-449). Nobody can promise that before testing, so each part follows the same steps:

1. Measure the best existing model or library on roads that our model has never seen.
2. Build our own version where mathematics can improve it.
3. Test both on the same hidden roads.
4. Use ours only if it scores better (REQ-448).

Accuracy means five things together: false alarms, missed holes, error in place, error in depth, and warning time. The first target is **at least 95 correct warnings out of 100**, measured separately for day, night, rain and fog (REQ-084).

Login, encryption, payments and the database stay on proven tools, because a mistake there can cost people money or privacy.

## Rides

- Build rides on the same map and warnings, so every trip has both (REQ-195).
- Test with pretend people and money before any real trip (REQ-343).
- Paid rides stay switched off until the needed government approval is saved in the system (REQ-209).
- What riders pay the platform is a setting: a cut, a fixed fee, nothing, a discount, or free for chosen riders (REQ-450).

## Privacy, safety and law

- Ask for consent before collecting location, and let people withdraw it (REQ-121).
- Blur faces and number plates before anyone else sees a picture or video (REQ-119).
- Delete video after 30 days by default (REQ-120).
- Keep identity papers in a separate locked place (REQ-346).
- Check every feature against Bangladesh law, and have a lawyer confirm before launch (REQ-123, 175).

## How the work is done

- Every piece of work starts from a REQ number, its story and its check.
- Whoever builds something doesn't approve it. It is tested, then the owner approves it, and only then is it Developed.
- A status changes at each handoff, with a short note on what was built, tested or found wrong.
- Quick fixes also pass a test and approval before riders get them (REQ-168).
- A new idea becomes a requirement first. It is not built directly.
