# Step 4: the pothole model

These twenty tasks build everything the model needs: marked pictures, training, a fair comparison on hidden roads, a model that looks through staff videos, and the page where the owner decides which model is live. A model is only trusted after it was measured on our own roads (REQ-084), so this step ends when the tools work. The score itself needs real rides and real marks.

## Defaults

| Topic | Default |
| --- | --- |
| Pictures | Only our own (REQ-080). Every training picture keeps where it came from: the team, the owner or a rider. |
| Pictures of riders | Not used for training at first. A setting allows it, after the agreement text for riders says so. |
| Choosing what to collect | Admins choose the hours, the places, the metres between two pictures and the most pictures of one ride. The choice counts for rides that arrive later. Pictures of felt bumps come first, and two pictures of one moment never do. |
| Kept pictures | A marked picture is kept as long as it is in the training set. When its sender deletes the account, it leaves the set. |
| Who marks | Staff with the right to mark pictures (REQ-086). Another right settles disagreements. |
| What is marked | A box around each danger, with its type, or around a lookalike such as a shadow, oil, tar, leaves, rubbish, paint or a drain cover (REQ-087). A picture without boxes says "nothing here". |
| Hard pictures | "Can't tell" when less than half is visible, a person can't recognise it, or it is farther than about 15 m (REQ-088). |
| Light and weather | Each picture says day, night or twilight, and dry, rain or fog, and also glare, low sun or under a flyover. Scores are counted for each. |
| Second look | A share of the marked pictures is marked by a second person who doesn't see the first marks. When they disagree, a person with the settling right decides. |
| Hidden roads | Dhaka is divided into squares of 500 m. A square is for learning, for tuning or hidden, and never changes. A picture within 30 m of a square with another use belongs to neither and isn't used. Two pictures of one hole can therefore never be on both sides. |
| Models compared | RF-DETR and D-FINE with weights learned from COCO only. Both have the Apache 2.0 licence (REQ-081, 445). YOLO26 has the AGPL licence, which would oblige us to open the whole service or buy a licence, so it isn't in our code. |
| Where it learns | On any computer with a graphics card, also a rented one. The tool is one command and leaves one model package. |
| Model package | One ONNX file and one page of facts: version, types, set of pictures, licence and scores. |
| Going live | A model is refused when it misses more holes than the live one, when its total score is lower, or when a condition gets clearly worse. One tap brings the old one back (REQ-090). |
| Accepted accuracy | Admins choose, for example, 90 of 100. The certainty of the model is first turned into a measured chance of being right. Finds below the level are "possible holes" (REQ-083, 085). |
| Following a hole | A find counts only when several pictures in a row show it at the place where the ride says it must be. One shadow doesn't decide (REQ-446). |
| Place of a hole | Our own formula from the height and angle of the camera and the speed of the bike (REQ-448). It is used only where it beats the simple way: the place of the bike at that moment. |
| Depth | Not guessed from one picture. A reviewer measures it or leaves it empty. The model says only the width it saw. |
| Warnings | A model never warns anybody by itself. Each find goes to manual review while review is on (REQ-428). |
| No model yet | Without a live model everything works as today, with bumps and reports only. |

## Tasks

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 1 | Training pictures and their marks | REQ-080, 086, 087, 088 | Box outside the picture, unknown type, nothing here, can't tell with boxes, too many boxes | A picture keeps its marks and its origin |
| 2 | Hidden roads | REQ-084 | Border of a square, same hole twice, changed shares, place outside Dhaka | A square stays on its side for ever |
| 3 | Next picture to mark | REQ-086 | Two people at once, no right, picture gone, no picture left | Nobody marks the same picture at the same time |
| 4 | Second look and settling | REQ-086, 088 | Same person twice, boxes a little apart, other type, settled twice | Every disagreement ends with one answer |
| 5 | Mark pictures on the dashboard | REQ-086, 452 | Keyboard only, touch, zoom, tiny box, both looks | A person can draw, change and remove a box |
| 6 | Choose what to collect | REQ-082 | Night only, places, no film fits, same moment twice | A changed choice changes which pictures come |
| 7 | Sets of pictures | REQ-080, 087 | Empty set, sender gone, same set twice, types with too few pictures | A set has a number, never changes, and can be downloaded |
| 8 | Scores | REQ-084, 449 | No holes, no finds, two finds on one hole, few pictures, each condition alone | The same finds always give the same scores with their margin of error |
| 9 | Train two models | REQ-081, 445 | Broken picture, missing type, stop and continue, no graphics card | One command trains both on drawn pictures |
| 10 | Comparison and model package | REQ-445, 449 | Equal scores, missing condition, other set, damaged file | A table names the winner and the reason |
| 11 | Bring in a model | REQ-090 | Wrong file, too large, same version twice, no right | A package appears with its scores |
| 12 | Going live and back | REQ-090 | Worse model, first model, two people at once, return twice | A worse model is refused and one tap returns |
| 13 | Models page on the dashboard | REQ-083, 090 | No model, no right, both looks, keyboard only | The owner sees each score and which model is live |
| 14 | Look through a ride | REQ-057, 426 | Damaged model, model changed meanwhile, long film, stopped in the middle | A checked film gives finds for each picture |
| 15 | Follow each hole through the film | REQ-446 | Shadow in one picture, lost for a moment, two holes side by side, standing still | Each hole is counted once |
| 16 | Place and width | REQ-060, 448 | Camera forwards and backwards, hill, bend, poor GPS, hole at the edge | The error in metres is lower than with the simple way |
| 17 | From certainty to a chance | REQ-083, 085 | Few examples, always right, always wrong | 90 means that 90 of 100 are right |
| 18 | Finds reach the review | REQ-016, 057, 085, 427 | Same find twice, bump and film together, known hole, account closed | A hole on a filmed ride waits for review once |
| 19 | Learn from the review | REQ-085, 087 | Approved, rejected, undone, can't tell | A decision puts the picture in line for marking |
| 20 | Whole step in a test | REQ-084, 090 | Test model from drawn pictures, live, return, no model | A drawn hole goes from the film to the map |

## Where a hole is

A picture shows a hole some metres ahead of the bike, so the place of the bike is the wrong place. Our own formula corrects this from the film and the route of the ride alone:

1. A point on a flat road that is seen at the angle *b* below the middle of the picture lies *h* / tan(*t* + *b*) metres ahead, where *h* is the height and *t* the tilt of the camera.
2. A real hole stays where it is while the bike moves. The metres the bike has passed plus the metres ahead must give the same number in every picture. The height, the tilt and the side turn that fit this best over all holes of the film are the ones of the camera. Nobody has to measure the phone.
3. A thing that moves along with the bike, such as its own shadow, breaks this rule and is dropped. So is a thing seen in fewer than three pictures while the bike moved.
4. Near and whole views count more than far or cut ones. In a bend, the route says how far the road leaves the straight line.

On drawn rides with normal GPS the place was about 1.1 m wrong, and 5.7 m with the simple way. On a road whose slope swings by three degrees it was 2.2 m against 4.3 m. The width was wrong by a few centimetres, and by 0.3 m on such a slope. Real rides must confirm these numbers. The numbers of the formula are in `config/finds.json`.

## From certainty to a chance

The certainty a model gives is not a chance: 0.9 can mean that 70 of 100 are right. Each decision of a reviewer about a find of this model is an example, and a curve with two numbers turns certainty into the measured share of right finds. Without decisions the curve starts at the score on the hidden roads, and a few decisions move it only a little. A surer find never gets a lower chance, and nothing ever counts as certain.

## The whole way in a test

`tests/models` holds a drawn road film and two drawn models that know one colour. The containers are checked with them: without a model the film gives nothing, then a model goes live, a second one replaces it, one tap brings the first back, and the drawn hole goes through the review to the map. `uv run python -m tests.drawn_ride ../../../tests/models`, run in `src/Services/Vision`, draws them again. These models can't see a real hole.

## Teaching a model

1. Download a set of pictures from the dashboard, and copy it to the computer with the graphics card.
2. In the folder `training`, run `uv run python -m training <set> <folder>`. When a model is already live, add `--live <its package>`. Both are then scored on the same hidden pictures, and without that comparison the new one can't go live. A stopped run continues when the same command is given again.
3. The folder then holds one model package for the dashboard and a table that compares the models. Both were scored on the hidden roads with the packed file itself, so the scores belong to exactly what will run.

`training/settings.toml` names the models, their first weights and every number of the learning. The makers publish these weights under Apache 2.0, but may have used other public pictures before COCO. Check that page of the maker before the first launch.

## Only the owner can bring

- Rides filmed by day in dry weather, on roads that may be used for learning and on roads that stay hidden.
- People who mark the pictures. The first useful set has some hundred holes on at least three roads.
- A computer with a graphics card for some hours, also a rented one.

## Exit check

- [x] A drawn hole goes from a film through the model and the review to the map.
- [x] Two models are compared on the same hidden pictures, and the reason for the choice is written down.
- [x] A worse model can't go live, and the old one returns with one tap.
- [ ] At least 95 of 100 warnings are correct in each condition tested, on real hidden roads (REQ-084). This waits for real rides.
