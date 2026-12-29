# Step 3: collecting and review

Step 3 is 40 tasks, one commit each, pushed in four groups of ten. It ends with a hole that is filmed on a ride, checked by the team and then warns riders, and with no unchecked picture visible to anyone.

## Defaults

| Topic | Default |
| --- | --- |
| Services | One new service, Evidence, holds uploads, rider reports and the review queue. It is apart from Live, so a flood of videos can never slow the hole map (REQ-174). |
| Python | One new service, Vision, checks, blurs and cuts pictures and videos. The pothole model joins it in step 4. It meets the others only through Kafka and the file storage. |
| File storage | Any storage that speaks S3, behind our own interface. [SeaweedFS](https://github.com/seaweedfs/seaweedfs) runs it ourselves, because it has the Apache 2.0 licence and the open version of MinIO is [no longer maintained](https://github.com/minio/minio). |
| Where files wait | Three separate places: new files that no person can open, checked and blurred files, and locked files. A file moves only after a check. |
| Finding holes in video | The model comes in step 4. Until then, bumps and a tap by the reviewer mark the place in a staff video, so the whole path already works. |
| Faces | [YuNet](https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet), MIT licence. |
| Hiding | A found place is replaced by a few flat colours, so nothing can be recovered. In a video the three frames before and after are covered too. When the model is unsure, it hides. Real pictures from Dhaka measure this before launch. |
| Number plates | A small [YOLOv9 model](https://github.com/ankandrew/open-image-models) looks at overlapping parts of the picture, because plates are small. It finds drawn Bangla plates of about 20 pixels. When it is unsure, it hides. Before launch it is measured on real pictures from Dhaka, and the licence of its weights is cleared, because the project names only the licence of its code. |
| Indecent pictures | A ready model with an open licence gives a score. Over the limit, the file is locked and the account is flagged. |
| Checked copies | Every picture becomes a new JPEG and every video a new MP4. Only the pixels and the moment of each frame are kept. Sound is left out, because it can hold private talk. |
| Rider clips | 10 seconds or a few pictures, sent on Wi-Fi unless the rider chooses otherwise (REQ-129). |
| Rider reports | They join within 10 m when danger, direction and road height are the same, until the owner answers [open decision 2](planning.md#open-decisions). |
| Fresh pictures | A report takes only pictures and videos made at that moment, never old ones from the phone. |
| Reports without an account | They wait on the phone and go when the rider signs in. |
| Order of sending | The report goes at once with any network, and its pictures follow on Wi-Fi. The rider can allow mobile data. A picture that waits longer than 14 days is dropped. |
| App closed | Android and iPhone wake the app when there is a network, so waiting reports still go. The phone chooses the moment. |
| Place chosen by hand | It has no accuracy, so the server and the reviewer know that GPS did not confirm it. |
| Manual review | On from the start (REQ-428). |
| Holes without a manual check | With the manual check off, a hole goes live when 3 different riders reported it, or one trusted rider. One rider who reports it three times still waits for the team. The number is a setting (REQ-039, 040, 041). |
| Trusted riders | A team member with the right to manage riders makes a rider trusted, with a reason. |
| Same trip | Reports of one rider about one hole within 30 minutes count as one trip, as a setting (REQ-053). |
| Details of such a hole | Its place is the middle of all reports, where exact ones count more. It gets the level Serious until a person measures it. |
| Once decided by a person | A hole that a person decided, or undid, never goes live by itself again. |
| Signs of fraud | A report with a sign never counts for a hole that goes live by itself, so a person looks at it. The signs are a pretended place, a place that the phone never came near, an impossible speed, the third report of one hole by one rider, a rider in the first 3 days, phones that report together at 3 holes, and low trust. All numbers are settings (REQ-051, 052). |
| No GPS, such as in a tunnel | The rider chooses the place by hand. The report waits for a person, and the rider loses no trust. |
| Where the phone was | The phone keeps its last places only in its memory. It sends how many metres it was from the danger, and never the route. |
| Hidden trust score | It goes from 0 to 100 and starts at 50. Approved reports raise it, rejected reports and signs lower it. The rider never sees it. The points are in `config/trust-points.json`. |
| Steps against misuse | Warning, upload limit (2 files a day for 7 days), suspension (7 days), then block. A step counts for 180 days. Very serious misuse may skip steps. The order, lengths and numbers are settings (REQ-170, 176). |
| What a step stops | Reports, pictures and videos, or only pictures and videos. The hole map and the warnings always go on (REQ-179). |
| What a rider sees | The kind of step, its reason and its end, but not who gave it. |
| Waiting reports | Reports made during a suspension wait on the phone and go afterwards. A block drops them. |
| Review of a step | A rider can ask once for each step, in the app. A team member other than the one who gave it decides, and the rider sees the answer. |
| A block follows the number | A blocked person who installs the app again, deletes the account or opens a new one with the same number stays blocked. Only a protected form of the number is kept, and only while the block lasts. A new owner of the number can ask for a review. Keeping it after a deletion is part of the legal check before launch (REQ-186). |
| Old reports of a blocked person | Every live hole that used one of their reports is listed, also when others confirmed it. The hole goes on warning until a person keeps it or takes it back to the review. When the block is lifted, the list forgets those holes (REQ-188). |
| Who a report came from | The review page never names the rider. A person who may also manage riders can open the rider from there, by a number without a name. |
| Files on the page of a rider | They open only when asked, so that a long history never counts as unusual viewing. |
| Viewing stopped for a team member | Another person with the right to manage riders can end the stop early, with a reason. The count then starts again. |
| Wrong warnings | After the ride the app lists its warnings, each with one button. The list stays on the phone and goes when the next ride starts. |
| Where a wrong warning goes | The danger joins the list of dangers to check again, with the number of riders who said so. It goes on warning until a person decides. A person who confirms, repairs or removes it settles all earlier ones. |
| Who called a warning wrong | Only the Evidence service knows. The hole map gets a random number, so one rider counts once for each danger. |
| Wrong warnings in a day | At most 20 for each rider, as a setting. Offline ones go when the app runs again with a network. |
| Rules for filming | Staff see them after the first tap on "Start collecting", and again when they change. Nothing is recorded before a yes. The text is a draft for the legal check before launch. |
| Recording a ride | One tap starts the ride and the video together. The video is 1080p with up to 60 pictures a second, in pieces of 3 minutes, without sound. Place and movement are kept beside it with the same clock. All numbers are settings (REQ-059). |
| When the video stops | A hot or full phone and a call that takes the camera stop only the video. Place, bumps and warnings go on, and the video starts again by itself. |
| Finding bumps | The phone finds them itself during the ride, from the push up or down, however it is fixed. Only the bump with its place and 1.5 seconds of its shape is kept. Braking, a standing engine and a falling phone don't count (REQ-058). |
| Hole or speed breaker | A hole starts with a drop and a breaker with a push up. This is only a hint for the reviewer. |
| Sending a ride | The route and bumps go first, then the videos, all only on free Wi-Fi. Each file leaves the phone once it has arrived. A ride that couldn't be sent in 14 days is deleted. |
| Time of a ride | Video, route and bumps share one running time of the phone, so a wrong clock can't move a picture. The server corrects the clock by comparing its own time when the ride arrives. |
| Pictures from a ride | Two for each bump, taken 4 and 8 metres before it, from the copy with hidden faces and number plates. Both numbers are settings. |
| Bump without a picture or a sure place | It stays in the ride, but no reviewer sees it. A gap of more than 4 seconds in the route gives no place. |
| Bumps as reports | A drop becomes a pothole report, a push up a speed breaker report. A reviewer decides on each. |
| Keeping rides | The route and bumps leave the server after 90 days, and at once when the person's account is deleted. |
| Video from another camera | On the dashboard page "Video from another camera". The route comes from a GPX file or from an own ride that the app recorded. The page shows picture and map side by side, so staff can check that both fit. |
| Wrong clock in a camera | The page looks for the nearest shift of whole or half hours, up to 14, that puts the video on the route. Staff can correct the start by the second. |
| Holes in such a video | Staff press a button at the moment the wheel reaches the hole. An own ride brings the bumps that the phone felt. |
| Reasons | Every admin action still needs a reason, except sending an own ride, which is only recorded. |
| What counts as a visit | A team member with the right to visit stands within 20 metres of the danger, with a position at least that exact, and takes a photo with the camera in the app. The gallery can't be used. The distance is a setting |
| When a visit counts | Once the photo is sent and checked. Until then the danger stays as it was. A visit also works without internet and is sent later |
| What a visit changes | "Still there" marks the danger as visited. "Repaired" ends its warning, also for an open manhole. A visit older than the latest look at the danger repairs nothing |
| Who teaches road lines | A team member chooses one of their own recorded rides on the dashboard, cuts the route where the road changes, and says which part is on a flyover. A ride never teaches by itself, because GPS can't tell a flyover from the road below |
| Bumps of other riders | Only staff rides record bumps for now. Riders join with the pothole model in step 4, because it needs their own yes to send places. |
| Low battery | At 20 percent, as a setting, only the video stops, and the app says so. A phone that is charging goes on filming (REQ-079). |
| Sharp pictures at speed | An iPhone gets a longest time for each picture, 1/500 of a second. Android chooses the time itself, so the app asks for a picture one step darker, which halves that time. |
| Recording with a locked phone | Android goes on. An iPhone lets no app film with a locked screen, so the app keeps the screen on, and only place and bumps go on when it is locked. |
| Phone switches off during a ride | Whole pieces are kept, and only the last unfinished one is lost. |
| Light for collecting | The app starts no recording when the sun is lower than 5 degrees, as a setting. Rain is a rule for the person, because the phone can't see it (REQ-429). |
| Video length of life | 30 days, as a setting (REQ-120). A picture that proves a live hole stays as long as the hole. |
| Under 18 | Uploads stay closed until a guardian agreed. The guardian confirms with a code sent to their own number. |
| Illegal content | The app only locks it. What happens next needs a lawyer, and the owner arranges that before launch (REQ-184). |
| Second look | A second person checks 5 in 100 decisions without seeing the first one, as a setting (REQ-106). |
| Can't tell | After two reviewers can't tell, the report leaves the queue. |
| Unusual viewing | A team member who opens more than 300 files in an hour, or 60 at night, can't open files for 24 hours. The owner gets an alert. All numbers are settings (REQ-183). |
| Real places and pictures | None are kept in the repository. Tests use drawn pictures and invented places. |

## The path of a file

1. The phone asks for a place to send a file, and gives its size, kind and fingerprint. Limits and blocks are checked here, before a byte is sent.
2. The phone sends the file in parts through the gateway, and goes on after a lost connection. The storage itself can't be reached from outside.
3. Vision removes hidden data such as the place inside the file, checks the content, and blurs faces and plates.
4. Only the blurred copy reaches the review queue. The first copy is deleted after a set time.
5. A reviewer approves, rejects or can't tell. An approved hole goes to Live through Kafka, and then to every phone.

## Tasks 1 to 10: Evidence service and safe files

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 1 | This plan | REQ-118, 175 | Links and requirement numbers are valid | Every open choice has a default |
| 2 | Evidence service with its own database, settings, health, image, backup and monitoring | REQ-146, 424 | Database missing, Kafka off, stopped while others run | It starts everywhere with no change to Live |
| 3 | File storage behind our own interface, with three separate places | REQ-128, 144, 180 | Storage off, wrong key, same file twice, file missing | No address opens a file without a right that ends |
| 4 | Uploads in parts that go on after a lost connection | REQ-048, 096 | Part missing, part twice, wrong fingerprint, larger than announced | A cut upload ends with the right file |
| 5 | Limits on number, size, length and repeated files | REQ-173, 181 | Exactly the limit, next day, same file from two people, many at once | A script sending one file many times is refused |
| 6 | Uploads pause before the storage is full | REQ-128, 182 | Just under and over each level, space freed again | Uploads pause while reports without a picture still work |
| 7 | Uploads need a confirmed number, and a guardian under 18 | REQ-185, 187 | No number, number changed, birthday today, guardian takes it back | Warnings work without a number and uploads ask for one |
| 8 | Deleting files after a set time | REQ-120, 142, 143 | Setting made shorter, hole still live, account deleted, storage off | A file is gone after its time, in every place |
| 9 | Vision service in Python, with tests, image and monitoring | REQ-133, 426 | Same message twice, broken file, stopped halfway | A file goes in and a checked copy comes out |
| 10 | Hidden data removed, and pictures and videos made anew | REQ-172, 180 | Place inside the file, wrong file type, tiny and huge picture, broken video | Nothing but the picture is left in the copy |

## Tasks 11 to 20: privacy checks and review

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 11 | Faces blurred | REQ-119 | No face, many, small, at the edge, sideways, in one video frame only | No readable face in the test set |
| 12 | Number plates blurred | REQ-119 | Bangla plate, slanted, dirty, plate lost for one frame | No readable plate in the test set |
| 13 | Indecent pictures locked away | REQ-172, 184 | Score at the limit, one bad frame in a video, model missing | A locked file can't be opened by any role |
| 14 | Hide one picture or video | REQ-171 | Hidden while open, hidden twice, shown again | It disappears for everyone, and the report stays |
| 15 | Report of a danger, with or without a file | REQ-048, 049, 050 | Outside Dhaka, sent twice, no file, file that fails the check | A report waits for review and warns nobody |
| 16 | Shared review queue | REQ-085, 105 | Two reviewers at once, reviewer leaves, connection lost | Two people never get the same report |
| 17 | Approve, reject or can't tell, with undo | REQ-047, 056, 106, 428 | Undo after a repair, approved twice, Live off meanwhile | An approved hole warns and shows who approved it |
| 18 | Second look at a small sample | REQ-106 | Same person refused, sample of 0 and 100 percent | A different person checks the sample |
| 19 | Review page in the dashboard | REQ-100, 105 | Keyboard only, empty queue, item taken away meanwhile | A report is approved in the browser |
| 20 | Alerts for unusual viewing of pictures | REQ-183, 347 | Normal busy day, many at night, right taken away while open | Unusual viewing stops and sends an alert |

## Tasks 21 to 30: rider reports and misuse

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 21 | Report button in both apps, only when stopped | REQ-048, 050, 122 | Moving, no GPS, no camera right, offline | A new user reports a hole in under 15 seconds |
| 22 | Reports and files wait on the phone and go later | REQ-097, 129 | App closed, phone full, mobile data only, sent twice | An offline report arrives once |
| 23 | Reports of the same hole are joined | REQ-055 | Both sides of the limit, other direction, flyover above, two holes close together | Three reports of one hole become one |
| 24 | Three different riders, one rider three times, and trusted riders | REQ-039, 040, 041, 053, 428 | Circling, review on and off, number of riders changed | Each rule gives the right result |
| 25 | Signs of fraud and a hidden trust score | REQ-051, 052, 340 | Fake GPS, impossible speed, phones that travel together, honest rider in a tunnel | Each sign sends the report to review |
| 26 | Warning, limit, suspension and block | REQ-169, 170, 176, 177, 179 | Ends by itself, very serious misuse, reason missing, blocked while uploading | Each step comes in order, and warnings go on |
| 27 | Ask for a review of a block | REQ-178, 186 | Same staff member refused, second request, reinstalled app | A different person decides |
| 28 | Old reports of a blocked person are checked again | REQ-188 | No reports, hole also confirmed by others, block lifted | Every hole that used the reports is listed |
| 29 | Reports of others and misuse pages in the dashboard | REQ-100, 169, 170, 171 | Two staff at once, no right, long history | Staff do each step in the browser |
| 30 | Wrong warning button after the ride | REQ-150 | No warning in the ride, hole already repaired, offline | The report reaches the queue with its hole |

## Tasks 31 to 40: staff rides and visits

| No. | Task | Requirements | Tests, including corner cases | Done when |
| --- | --- | --- | --- | --- |
| 31 | Rules for filming, shown before the first recording | REQ-124, 429 | Not accepted, rules changed later | No recording starts before a yes |
| 32 | Recording on Android with video, GPS, time and bumps | REQ-058, 059, 062, 427 | Call comes in, phone hot, phone full, screen locked | One tap before the ride is enough |
| 33 | Recording on iPhone | REQ-059, 062, 427 | Same cases as Android, app sent to the background | Both apps give the same kind of files |
| 34 | Low battery stops video and never warnings | REQ-079 | Exactly the level, charging, two phones | Video stops and warnings go on |
| 35 | Bumps found while riding | REQ-058, 060 | Speed breaker, hard braking, phone falls, standing engine | A drawn bump is found at the right place |
| 36 | Staff rides sent, cut and matched with GPS by time | REQ-057, 060, 427 | Clock differs, GPS gap, ride cut in two files | Each picture has the right place |
| 37 | Video from another phone or camera | REQ-063 | No time in the file, wrong time zone, GPS from another ride | Pictures land at the right places |
| 38 | Proof of a visit with a live photo | REQ-045, 046, 054 | Gallery photo, 100 m away, fake GPS, offline | Only a real visit is marked as visited |
| 39 | Record road lines, and show them on the dashboard map | REQ-071, 074 | Bad GPS, line removed, flyover above a road | A ride teaches a road line that staff can see |
| 40 | Finish check | REQ-118, 180, 427, 428 | Whole path from a filmed hole to a warning, flood of uploads | A filmed hole warns after review, and no unchecked picture is visible |

## Exit check

- [ ] A hole in a test video reaches the hole map after review and warns in a replayed ride.
- [ ] No role and no address opens a file before its check.
- [ ] No readable face or plate is left in the test set, with real Dhaka pictures from the team.
- [ ] A flood of uploads doesn't slow the hole map.
- [ ] Back and front camera are compared on slow, safe rides by day (REQ-064).
- [ ] The tester checks each requirement and the owner approves it before it is marked Developed.

The comparison of cameras and the test with real pictures need the owner's phone and a safe ride. The legal steps for illegal content need a lawyer.

Each task is done as in [step 1](foundation.md#how-each-task-is-done).
