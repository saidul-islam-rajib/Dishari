# Finding holes

[All requirement areas](README.md)

## REQ-057: Video and pictures are the main way to find holes

**Status:** Ready to test · **Agreed:** Decided

Recorded while riding, not bumps only.

**Example:** The owner rides past a hole on the left without touching it. The bump sensor feels nothing, but the video shows the hole clearly.

**How to check:** Holes in a test video are found without using bump data.

## REQ-058: Bump sensing supports video

**Status:** In development · **Agreed:** Decided

Riders' phones also collect holes from bumps, useful in the dark, fog or water.

**Example:** On a dark, foggy night the camera sees almost nothing. Karim's wheel hits a hole, and his phone records the bump and the place.

**How to check:** A known hole ridden over is recorded as a bump at the right place.

## REQ-059: Accurate recording at 40 to 50 km/h

**Status:** In development · **Agreed:** Decided

Suggested: 1080p at 60 frames a second and a fast shutter by day.

**Example:** The owner rides at 45 km/h with the phone on the bike. When the video is paused later, the hole is sharp, not a blur.

**How to check:** At 50 km/h, clear daytime holes are visible and placed within the set distance.

## REQ-060: Record holes as accurately as possible

**Status:** Ready to test · **Agreed:** Decided

It doesn't have to be 100%, but recording must be more precise than warning.

**Example:** The team measures a hole by hand and compares it with the saved place. The app is 4 m off, and that number is written in the report.

**How to check:** Measured position error is reported against holes checked by hand.

## REQ-061: Phones and software only, except a bike tracker

**Status:** Undeveloped · **Agreed:** Decided

No other hardware, except maybe a GPS unit for adding holes. Replaces the 3D camera and survey vehicle plan. From 30 December, a tracker device on the bike is also allowed, for REQ-521 to 523.

**Example:** An agent suggests adding a radar to the bike. The answer is no, because riders have only their phones.

**How to check:** Every feature except bike tracking works with phones alone.

## REQ-062: One phone records, another phone warns

**Status:** In development · **Agreed:** Decided

The recording phone is on the back of the bike, facing backwards. The Android phone stays in a pocket for warnings.

**Example:** The owner fixes one phone at the back of the bike to film the road. The Android phone stays in a pocket and vibrates before holes.

**How to check:** One trip produces usable video and working warnings at the same time.

## REQ-063: Bring in video recorded outside the app

**Status:** Ready to test · **Agreed:** Suggested, then approved

Until the iPhone app is ready, video from another phone or camera needs a way in, matched to GPS by time.

**Example:** The owner films a 40-minute trip with another phone. The video is uploaded later, and the system matches each hole to its place by the time.

**How to check:** A video from another phone uploads and its holes land at the right places.

## REQ-064: Compare back and front camera

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Slow, safe daytime tests, then keep the better one.

**Example:** The owner films the same slow daytime route once from the back and once from the front. The team counts clear holes in each and keeps the better one.

**How to check:** A written comparison picks one.

## REQ-427: Staff collect potholes on a ride with this same app

**Status:** Ready to test · **Agreed:** Decided

Admin and staff ride at about 40 km/h with the phone on a mount that sees the road, never in a pocket. The app finds the holes in the video. Suggested way: tap "Start collecting" before moving and touch nothing while riding. The phone records video, GPS, time and bumps. Many pictures of the same hole count as one hole. The ride counts as the visit, with the video as proof in place of the live photo in REQ-046.

**Example:** Rafi mounts the phone, taps "Start collecting" and rides through Place D at 40 km/h. After the ride, 12 holes with pictures wait for review.

**How to check:** On a test road with known holes, a ride at 40 km/h puts each clearly visible hole in the review queue once, with a picture and a place.

## REQ-429: Collect potholes only by day and in dry weather

**Status:** In development · **Agreed:** Decided

Staff don't collect at night or on a rainy day, because pictures get blurred. This is only about collecting. Riders still get warnings at night and in rain, because those come from the saved map.

**Example:** It starts to rain, so Rafi stops collecting. That night Karim rides the same road in the rain and is still warned about the holes saved in the morning.

**How to check:** The collecting guide says day and dry weather only. A hole collected by day also gives a warning at night and in rain.

## REQ-430: Finding hidden holes is out of scope for now

**Status:** Undeveloped · **Agreed:** Decided

A hole hidden by water or by a vehicle in front doesn't have to be found. Suggested way: the warning for a road covered with water (REQ-020) and the stronger warning for a hole that was already saved (REQ-021) both stay.

**Example:** A bus covers a hole while Rafi rides behind it. The app doesn't find it, and the test doesn't count this as a mistake.

**How to check:** Holes hidden in the test video are not counted as missed holes. They are listed separately.
