# AI model

[All requirement areas](README.md)

## REQ-080: Own data only

**Status:** Ready to test · **Agreed:** Decided

No public pothole photos or locations.

**Example:** A developer finds a free set of pothole photos online. It isn't used. The model learns only from pictures by the owner, the team and riders.

**How to check:** Every training picture is traceable to the owner, the team or a rider.

## REQ-081: Start from YOLO, then build our own model

**Status:** In development · **Agreed:** Decided

General YOLO weights are allowed because they contain no potholes. Its licence must be checked in planning. YOLO is the starting point. The final choice comes from the comparison in REQ-445.

**Example:** YOLO already knows shapes such as cars and people, but not potholes. It is trained with the owner's pictures until it finds Dhaka's holes.

**How to check:** The trained model finds holes in the owner's own unseen pictures.

## REQ-082: Data collection can be changed to suit the owner

**Status:** Ready to test · **Agreed:** Decided

Choose what to collect, then train, then give a final result.

**Example:** This week the owner wants only night videos under the metro line. They change the setting, collect them, train the model and see the new result.

**How to check:** Changing the collection settings changes what is recorded.

## REQ-083: Admin sets the accepted accuracy

**Status:** In development · **Agreed:** Decided

Missing a real hole is worse, but warnings still need high accuracy.

**Example:** The admin sets the accepted accuracy to 90. A find with 85 warns nobody and goes to review. If the admin lowers it to 80, a find like that can warn riders.

**How to check:** Raising the level reduces what is allowed to warn.

## REQ-084: At least 95 of 100 warnings correct

**Status:** In development · **Agreed:** Default, no change asked

Measured separately for day, night, rain and fog.

**Example:** The tester rides roads the model has never seen and gets 100 warnings. At least 95 lead to a real hole. The same count is done for night, rain and fog.

**How to check:** Checked by hand on road sections the model has never seen.

## REQ-085: Possible holes go to manual review

**Status:** Ready to test · **Agreed:** Decided

Used later to improve the model. Busy roads come first.

**Example:** The model is unsure about a dark shape. Sadia opens the picture, sees a real hole and marks it. That picture also helps train the next model.

**How to check:** Unsure finds appear in the review queue.

## REQ-086: Admin or team marks holes in pictures

**Status:** Ready to test · **Agreed:** Decided

Only roles with that permission.

**Example:** Sadia's role allows marking, so she draws a box around the hole in a picture. Rafi's role is only for reading reports, so he can't.

**How to check:** A role without the permission can't mark.

## REQ-087: Collect lookalikes as "not a hole"

**Status:** Ready to test · **Agreed:** Default, no change asked

Shadows, oil, wet patches, tar, leaves, rubbish, paint and drain covers.

**Example:** A tree shadow looks just like a hole. The team labels it "not a hole", and the next model stops making that mistake.

**How to check:** The training set has labelled examples of each.

## REQ-088: Rules for hard pictures

**Status:** Ready to test · **Agreed:** Default, no change asked

Label a hole if at least half is visible, a person can recognise it and it is about 15 m or closer. Otherwise "can't tell". Collect glare, low sun and under-flyover pictures separately.

**Example:** A bus covers most of a hole in the picture. Less than half is visible, so Sadia picks "can't tell" and doesn't guess.

**How to check:** A sample of labels follows the rules.

## REQ-089: Choose which cracks and small holes to ignore

**Status:** In development · **Agreed:** Decided

To be decided later with pictures.

**Example:** The owner looks at 30 pictures of thin cracks and says which ones a bike can ride over safely. These go into a picture guide for the team.

**How to check:** A picture guide exists for ignored types.

## REQ-090: New model goes live only if it is better

**Status:** Ready to test · **Agreed:** Default, no change asked

With one-tap return to the old one.

**Example:** The new model finds more holes by day but fewer at night, and its total score is lower. It is not used. If a live model goes wrong, one tap brings back the old one.

**How to check:** A worse model is refused, and the old one can be restored.

## REQ-091: Follow the government pothole definition

**Status:** In development · **Agreed:** Decided

Highways (RHD) meaning, and LGED size levels as a guide.

**Example:** A label says "pothole, moderate". An engineer at the roads office understands it, because the words follow the government guide.

**How to check:** Labels map to the official terms.

## REQ-241: Replay a recorded trip as a test

**Status:** In development · **Agreed:** Suggested, then approved

Runs a saved trip through the app without riding.

**Example:** The team can't ride this week. They replay last week's trip on a desk and check every warning.

**How to check:** The same recorded trip gives the same warnings each time.

## REQ-242: Works with different bikes and phones

**Status:** In development · **Agreed:** Suggested, then approved

Bumps and video differ from one bike and phone to another.

**Example:** Nila rides a small scooter and Karim a sports bike. The app finds the same hole for both.

**How to check:** Accuracy is measured on at least three bikes and three phones.

## REQ-243: Measure whether riders really slow down

**Status:** In development · **Agreed:** Suggested, then approved

Shows if the app helps. Uses only data riders agreed to share.

**Example:** The report shows that riders with a warning passed the hole more slowly. This is proof that the app helps.

**How to check:** A report compares speed near holes with and without a warning.

## REQ-445: Use the best current techniques to understand potholes

**Status:** In development · **Agreed:** Decided

For pictures and videos. Suggested way: train at least two of the best models of the day on our own pictures and keep the winner. Check for newer models, and check each model's licence, when training starts.

**Example:** The model agent trains three models on the same pictures from Dhaka. One finds more real holes with fewer mistakes, so that one goes into the app.

**How to check:** All models are scored on the same Dhaka test roads. The winner is kept, and the reason is written down.

## REQ-446: Follow each hole through the video

**Status:** Ready to test · **Agreed:** Suggested, then approved

The model looks at many pictures of the same hole as the bike comes closer, not only one. One blurred or shadowed picture then doesn't decide the answer. Helps REQ-422 and REQ-427.

**Example:** In one picture, a shadow looks like a hole. In the next ten pictures it doesn't, so the model drops it. A real hole stays in all of them.

**How to check:** On test videos, each hole is counted once. There are fewer false finds than when every picture is judged alone.

## REQ-448: Build our own model or library where mathematics makes it better

**Status:** In development · **Agreed:** Decided

We don't use an existing model or library when our own mathematics can improve on it. Suggested way: test the best existing one first, then ours on the same hidden roads, and change only when ours scores better. Login, encryption, payments and the database stay on proven tools.

**Example:** A ready-made library puts a hole 9 m from its real place. The model agent writes its own formula with the camera angle and the bike's speed, and the error falls to 4 m. Our own version is used.

**How to check:** For each part we build ourselves, a short page shows the mathematics, the score of the best existing one and our score on the same test. Ours is used only if it is better.

## REQ-449: Higher accuracy than the best models available today

**Status:** In development · **Agreed:** Decided

Suggested way: accuracy means five things together: false alarms, missed holes, error in place, error in depth, and warning time. We compare with the best public models we can run, on our own hidden Dhaka roads, and repeat this when a better one appears. Works with REQ-084 and REQ-445.

**Example:** A new public model comes out in March. The tester runs it on our hidden test roads. Ours misses 4 of 100 holes and the new one misses 7, so ours stays.

**How to check:** A table shows our model and the best public models on the same hidden roads. Ours is better in total, and it is not worse at missed holes. The date and the version of each model are written down.
