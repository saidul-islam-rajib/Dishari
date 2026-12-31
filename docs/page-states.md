# Loading, bad internet and pages that aren't available

No page stays blank or stuck. The dashboard and both phones say in plain words what happened and offer "Try again". Pothole warnings, a ride and the emergency button never wait for a page.

## Defaults

| Topic | Default |
| --- | --- |
| One shared part | A page hands its data to one part, which shows loading, slow, failed, old and ready. A page never draws these itself. |
| Times | Grey shapes after 0.3 seconds, "slow" after 5, stopped after 20. They stand in [waiting.json](../config/waiting.json); the phones stop after `answerSeconds` in [app.json](../config/app.json). |
| Only reading stops by itself | A request that changes something is never stopped half way, because nobody would know if it worked. |
| Old data | Stays on the page with the time it was loaded. |
| The start without internet | The dashboard says that the server can't be reached. The person stays signed in. |
| Pause for repairs | An admin switches it on in the settings and can write when it ends. It stops the phone apps only. The dashboard goes on, so that the team can work and end the pause. |
| What works during a pause | The hole map, kinds of danger, emergency alerts, contacts and numbers, a trip that is already running, the settings, and staying signed in. New bookings wait. The list is in the settings file of the gateway. |
| Paying again | The server knows one charge for each order. A second try never makes a second charge. |

## Tasks

| No. | Task | Tests, including corner cases | Done when |
| --- | --- | --- | --- |
| 1 | Pause in the gateway | Safe paths, both systems, the dashboard, the end of the pause | A phone gets a clear answer and SOS works |
| 2 | Shared part and all pages of the dashboard | Slow, no answer, no internet, no right, removed, broken page, old data, every page with its service off | No page is blank or stuck |
| 3 | Shared part on the phones | The same, back from no internet, during a ride | One part shows every state |
| 4 | All pages of the phones | First look without internet, empty lists, the button to try again | No page keeps saying "Loading" |
| 5 | Pause, old app, signed out and unknown pages on the phones | During a ride, SOS from every page, the end of the pause | Each has its own page with a way on |
