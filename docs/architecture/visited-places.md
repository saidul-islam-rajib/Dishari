# Visited places

The owner decided this on 30 December 2026 (REQ-544, 545). Everything here is **planned**. A rider sees two pages, and only for themselves:

| Page | Shows |
| --- | --- |
| My Bangladesh | Visited districts and thanas in colour, "5 of 64 districts", visits of each thana, and the most visited ones |
| Where I ride most | Small squares on the map. The more rides, the stronger the colour. For this month, this year or all time, with a list of the top places |

## From a ride to a colour

```mermaid
flowchart TB
    Phone["Ride on the phone"] --> PC["Phone finds thanas and squares itself"]
    PC -->|"thana, times, km, squares<br/>no path"| Join
    Dev["Places of the bike's tracker"] --> TC["Tracking finds thanas and squares"]
    TC --> Join["Same person, same time?<br/>Join into one visit"]
    Join --> Real{"Real visit?"}
    Real -- no --> Drop["Counts nothing"]
    Real -- yes --> Save["Visits, kept for the set days"]
    Save --> Count["Counts only, kept"]
    Count --> Map["Both maps"]
    classDef planned fill:#eceff3,stroke:#6e7781,color:#24292f,stroke-dasharray:6 4
    class Phone,PC,Join,Dev,TC,Real,Drop,Save,Count,Map planned
```

Tracking owns this. Rides that the phone records count too, so both pages work without a tracker. The owner named the tracker, and counting phone rides is our addition.

| Topic | Rule |
| --- | --- |
| Real visit | At least the set distance ridden, or the set time spent, inside the thana. First values: 1 km or 5 minutes |
| Wrong GPS point | Places with a large error, and jumps that no bike can make, are left out before anything is counted |
| Road along a border | Leaving and coming back within 30 minutes is one visit |
| Tracker and phone saw the same ride | Visits of one person that overlap in time become one. The better places decide the thana |
| Phone was offline for long | Its ride is joined while the visits are still saved. After that, it counts only for days on which the tracker saw nothing |
| Same ride sent twice | It has one number and counts once |
| Bike on a truck, lent or stolen | A stolen bike counts nothing. For the rest, the rider can remove a ride with "This wasn't me" while it is still saved |
| Colour of a square | Number of rides through it, not minutes, so a traffic jam doesn't look like a favourite place |

## The map and its borders

Both pages draw our own simple map of Bangladesh from a small file inside the app. It works offline and doesn't depend on Google Maps or OpenStreetMap.

| Topic | Choice |
| --- | --- |
| Source | District and upazila borders of the Bangladesh Bureau of Statistics, published by the [UN's OCHA](https://data.humdata.org/dataset/cod-ab-bgd) |
| Licence | Listed as [CC BY-IGO](https://eduspatia.com/knowledge-centre/data-library/administrative-boundaries/bangladesh/), which allows our use with a credit on the page. The dataset page that we read didn't state it, so it is checked in the download itself before the file goes into the app |
| "Thana" outside cities | The upazila, such as Kuliarchar in Kishoreganj |
| "Thana" inside big cities | This source has each city corporation as one area. So Dhaka city is coloured as a whole at first. City thanas are added when a source with a fitting licence is found |
| Other source | OpenStreetMap. Its licence asks that a changed copy of the data is shared under the same licence, so its borders would stay in a separate file |
| Size | Borders are simplified for the picture. The full borders are used for counting |

**New or changed thanas.** New upazilas are still being made. Every border file has a version and a first day, and an admin brings in a new one from the dashboard after a preview.

- Old counts are never thrown away. They stay under the name they were counted for.
- When a thana is split, a new part gets its colour only if the rider's saved squares lie inside it. Otherwise it waits for the next visit.
- "5 of 64" always uses the newest number of districts.

## Privacy

- Off until the rider opens the page and turns it on. It can be turned off, or deleted at once.
- No other person can open it, also not in a shared ride or a profile. Staff have no page for it.
- After the [tracker's exact places](bike-tracker.md#who-sees-the-place) are deleted, only counts remain: thana and month, square and month. No day, time or path.
- The first and last part of each ride is left out of the squares. The length left out is different for each place and stays the same for that place, so many rides together don't point at a home. Squares at the saved Home and Office are never drawn.
- A picture for friends is made only of the thana map.
- Deleting the account deletes everything here.

## Tests that must exist

- A ride through two districts colours both and the right thanas.
- One wrong point across a border, and a road that crosses the same border ten times.
- Tracker and phone together, one of them late, and the same ride sent twice.
- A ride over midnight and over the end of a month.
- A split thana, and a border file with a mistake that the preview must refuse.
- Fifty rides from one home: no square and no gap in the picture gives the home away.
- Another account and a staff member ask for the page, and both are refused.
- Delete while a ride is still on its way from an offline phone: the map stays empty.
