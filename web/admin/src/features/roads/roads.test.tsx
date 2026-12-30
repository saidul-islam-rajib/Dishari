import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import type { TrackPoint } from "@/shared/ownRides.ts";
import { danger, startWithDangers } from "@/testing/dangers.ts";
import { open, Refusal } from "@/testing/server.tsx";
import { type RoadLine, readLaneShares } from "./roads.ts";
import { cutAt, joinWithBefore, type RoadPart, type Stretch, toLessons, wholeRide } from "./stretches.ts";

const metre = 1 / 111_195;
const point = (second: number): TrackPoint => ({
  atMs: second * 1000,
  latitude: 23.8 + second * 10 * metre,
  longitude: 90.4,
  accuracyMetres: 5,
  speed: 10,
  direction: 0,
  pretended: second === 3,
});
const points = Array.from({ length: 21 }, (_, second) => point(second));

const line = (id: string, more: Partial<RoadLine> = {}): RoadLine => ({
  id,
  road: "Main",
  height: "Ground",
  points: [point(0), point(20)].map(({ latitude, longitude }) => ({ latitude, longitude })),
  lanes: null,
  rides: 2,
  learnedAt: "2027-01-01T00:00:00Z",
  version: 3,
  name: null,
  ...more,
});

const noScore = { sureRight: 0, sureWrong: 0, unsureRight: 0, unsureWrong: 0 };

const everyRight = ["dangers.view", "roads.change", "rides.record"];

const start = (
  lines: RoadLine[],
  permissions = everyRight,
  rides = [{ id: "r", startedAt: "2027-01-01T00:00:00Z" }],
) =>
  startWithDangers([danger("a")], permissions)
    .on("GET /admin/road-lines", () => lines)
    .on("GET /admin/road-lines/lane-score", () => noScore)
    .on("GET /rides", () => ({ items: rides, hasMore: false }))
    .on("GET /rides/r", () => ({ id: "r", startedAt: "2027-01-01T00:00:00Z", points, bumps: [] }));

describe("the parts of a ride", () => {
  it("are cut at the nearest point and joined again", () => {
    const cut = cutAt(wholeRide(points), points, { latitude: point(8).latitude, longitude: 90.4001 });
    expect(cut.map(({ from, to }) => [from, to])).toEqual([
      [0, 8],
      [8, 20],
    ]);
    expect(cutAt(cut, points, point(8))).toEqual(cut);
    expect(cutAt(cut, points, point(0))).toEqual(cut);
    expect(joinWithBefore(cut, 1)).toEqual(wholeRide(points));
  });

  it("forget the lane when joined parts were ridden in different lanes", () => {
    const cut = cutAt(wholeRide(points), points, point(8)).map((stretch) => ({
      ...stretch,
      lanes: 3,
      lane: 1,
    }));
    expect(joinWithBefore(cut, 1)[0]).toMatchObject({ to: 20, lanes: 3, lane: 1 });
    const changed = cut.map((stretch, index) => ({ ...stretch, lane: index + 1 }));
    expect(joinWithBefore(changed, 1)[0]).toMatchObject({ to: 20, lanes: null, lane: null });
  });

  it("are sent in lessons no larger than the server takes, and share the point between them", () => {
    const lessons = toLessons(wholeRide(points), points, 8, 50);
    const seconds = lessons.map((parts) => parts.map(({ fixes }) => fixes.map((fix) => fix.seconds)));
    expect(seconds.map((parts) => parts.map((one) => [one[0], one.at(-1)]))).toEqual([
      [[0, 7]],
      [[7, 14]],
      [[14, 20]],
    ]);
    expect(lessons[0]?.[0]?.fixes[3]?.pretended).toBe(true);
    const cut = cutAt(wholeRide(points), points, point(8));
    expect(toLessons(cut, points, 100, 1)).toHaveLength(2);
    expect(toLessons(cut, points, 100, 50)).toHaveLength(1);
  });

  it("that are left out or empty are not sent", () => {
    expect(toLessons([{ ...(wholeRide(points)[0] as Stretch), road: null }], points)).toEqual([]);
    expect(toLessons(wholeRide([]), [])).toEqual([]);
  });
});

describe("the road lines", () => {
  it("get a name that people know", async () => {
    const server = start([line("a", { name: "Old Road" })]).on("POST /admin/road-lines/name", () =>
      line("a"),
    );
    const user = await open("/roads");
    await user.click(await screen.findByRole("button", { name: /^Name Old Road, Main road/ }));
    const field = screen.getByLabelText("Name of the road");
    expect(field).toHaveValue("Old Road");
    await user.clear(field);
    await user.type(field, "New Road");
    await user.type(screen.getByLabelText("Reason"), "Renamed");
    await user.click(screen.getByRole("button", { name: "Name" }));

    await waitFor(() =>
      expect(server.sent("POST /admin/road-lines/name")[0]?.body).toEqual({
        id: "a",
        version: 3,
        name: "New Road",
        reason: "Renamed",
      }),
    );
  });

  it("are on the map and in the list, and a wrong one is removed", async () => {
    const server = start([
      line("a"),
      line("b", { height: "Raised", rides: 7, lanes: { count: 4, metres: 3, rides: 2 } }),
    ]).on("POST /admin/road-lines/remove", () => line("b"));
    const user = await open("/roads");
    const rows = within(await screen.findByRole("region", { name: "Road lines" })).getAllByRole("row");
    expect(rows[2]).toHaveTextContent("Main road, On a flyover or bridge");
    expect(within(rows[2] as HTMLElement).getByRole("cell", { name: "4" })).toBeVisible();
    await waitFor(() => expect(document.querySelectorAll("polyline.known")).toHaveLength(2));

    await user.click(within(rows[2] as HTMLElement).getByRole("button", { name: "Show on the map" }));
    await waitFor(() => expect(document.querySelector("polyline.chosen")).toHaveAttribute("data-id", "b"));

    await user.click(within(rows[2] as HTMLElement).getByRole("button", { name: /^Remove:/ }));
    await user.type(screen.getByLabelText("Reason"), "Wrong level");
    await user.click(screen.getByRole("button", { name: "Remove" }));
    await waitFor(() =>
      expect(server.sent("POST /admin/road-lines/remove")[0]?.body).toEqual({
        id: "b",
        version: 3,
        reason: "Wrong level",
      }),
    );
  });

  it("show how often phones would have known the lane", async () => {
    start([]).on("GET /admin/road-lines/lane-score", () => ({
      sureRight: 19,
      sureWrong: 1,
      unsureRight: 41,
      unsureWrong: 39,
    }));
    await open("/roads");
    expect(
      await screen.findByText(
        "Lane on all rides that told it: 100 positions checked. The phone would have been sure in 20% of them, and then right in 95%. Its best guess was right in 60%.",
      ),
    ).toBeVisible();
    expect(readLaneShares(noScore)).toBeNull();
    expect(readLaneShares({ ...noScore, unsureWrong: 4 })).toEqual({ all: 4, sure: 0, right: 0, guess: 0 });
  });

  it("can only be seen without the right to change them", async () => {
    start([], ["dangers.view"]);
    await open("/roads");
    expect(await screen.findByText("No road line has been taught yet.")).toBeVisible();
    expect(screen.queryByRole("button", { name: "Teach from one of your rides" })).toBeNull();
  });

  it("are shown on the map of the holes when asked", async () => {
    const server = start([line("a")]);
    const user = await open("/map");
    const box = await screen.findByLabelText("Show road lines on the map");
    expect(server.sent("GET /admin/road-lines")).toHaveLength(0);
    await user.click(box);
    await waitFor(() => expect(document.querySelectorAll("polyline")).toHaveLength(1));
    await user.click(box);
    await waitFor(() => expect(document.querySelectorAll("polyline")).toHaveLength(0));
  });
});

describe("teaching roads", () => {
  async function chooseRide() {
    const user = await open("/roads");
    await user.click(await screen.findByRole("button", { name: "Teach from one of your rides" }));
    await user.selectOptions(await screen.findByLabelText("Ride"), "r");
    await screen.findByRole("region", { name: "Part 1" });
    return user;
  }

  async function cutInTheMiddle() {
    const picture = await screen.findByRole("img", { name: /Test map/ });
    await waitFor(() => expect(picture.querySelector("polyline.chosen")).not.toBeNull());
    vi.spyOn(picture, "getBoundingClientRect").mockReturnValue(new DOMRect(0, 0, 400, 400));
    const degrees = 360 / 2 ** 16;
    const clientY = 200 - ((10 * 10 * metre) / degrees) * 400;
    fireEvent.click(picture.querySelector("polyline.chosen") as Element, { clientX: 200, clientY });
    return screen.findByRole("region", { name: "Part 2" });
  }

  it("sends the flyover as its own part, and leaves parts out", async () => {
    const server = start([]).on("POST /admin/road-lines/learn", () => ({
      id: "x",
      newLines: 2,
      betterLines: 0,
      lane: noScore,
    }));
    const user = await chooseRide();
    const second = within(await cutInTheMiddle());
    await user.selectOptions(second.getByLabelText("Road level"), "Raised");
    await user.selectOptions(
      within(screen.getByRole("region", { name: "Part 1" })).getByLabelText("Road"),
      "",
    );
    await user.type(screen.getByLabelText("Reason"), "New flyover");
    await user.click(screen.getByRole("button", { name: "Teach these roads" }));

    expect(await screen.findByText(/New road lines: 2/)).toBeVisible();
    const sent = server.sent("POST /admin/road-lines/learn")[0]?.body as
      | { parts: RoadPart[]; reason: string }
      | undefined;
    const parts = sent?.parts ?? [];
    expect(sent?.reason).toBe("New flyover");
    expect(parts.map(({ road, height }) => [road, height])).toEqual([["Main", "Raised"]]);
    expect([parts[0]?.fixes[0]?.seconds, parts[0]?.fixes.at(-1)?.seconds]).toEqual([10, 20]);
  });

  it("tells the lane that was kept, and forgets it when the number of lanes changes", async () => {
    const server = start([]).on("POST /admin/road-lines/learn", () => ({
      id: "x",
      newLines: 1,
      betterLines: 0,
      lane: noScore,
    }));
    const user = await chooseRide();
    const lanes = screen.getByLabelText("Lanes in this direction");
    expect(within(lanes).getAllByRole("option")).toHaveLength(7);
    expect(screen.queryByLabelText("Lane you kept to the whole way")).toBeNull();
    await user.selectOptions(lanes, "1");
    expect(screen.getByLabelText("Lane you kept to the whole way")).toHaveValue("1");
    await user.selectOptions(lanes, "3");
    const lane = screen.getByLabelText("Lane you kept to the whole way");
    expect(lane).toHaveValue("");
    await user.type(screen.getByLabelText("Reason"), "Lanes");
    await user.click(screen.getByRole("button", { name: "Teach these roads" }));
    await screen.findByText(/New road lines: 1/);
    expect(screen.queryByText(/^Lane on/)).toBeNull();

    await user.click(screen.getByRole("button", { name: "Teach from one of your rides" }));
    await user.selectOptions(await screen.findByLabelText("Ride"), "r");
    await user.selectOptions(await screen.findByLabelText("Lanes in this direction"), "3");
    await user.selectOptions(
      screen.getByLabelText("Lane you kept to the whole way"),
      "2, counted from the left",
    );
    await user.type(screen.getByLabelText("Reason"), "Lanes");
    await user.click(screen.getByRole("button", { name: "Teach these roads" }));
    await screen.findByText(/New road lines: 1/);
    expect(
      server
        .sent("POST /admin/road-lines/learn")
        .map(({ body }) => (body as { parts: RoadPart[] }).parts.map(({ kept }) => kept)),
    ).toEqual([[null], [{ lanes: 3, lane: 2 }]]);
  });

  it("joins two parts again", async () => {
    start([]);
    const user = await chooseRide();
    await cutInTheMiddle();
    await user.click(screen.getByRole("button", { name: "Join with the part before" }));
    expect(screen.queryByRole("region", { name: "Part 2" })).toBeNull();
  });

  it("says when the position was too bad, and a second try uses the same number", async () => {
    const server = start([]).on(
      "POST /admin/road-lines/learn",
      () => new Refusal(400, { code: "roads.nothing_learned", field: "parts", details: {} }),
    );
    const user = await chooseRide();
    await user.type(screen.getByLabelText("Reason"), "Try");
    await user.click(screen.getByRole("button", { name: "Teach these roads" }));
    expect(await screen.findByText(/No road could be learned/)).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Teach these roads" }));
    await waitFor(() => expect(server.sent("POST /admin/road-lines/learn")).toHaveLength(2));
    const [first, next] = server
      .sent("POST /admin/road-lines/learn")
      .map(({ body }) => (body as { id: string }).id);
    expect(first).toBe(next);
  });

  it("needs a ride, and can be left", async () => {
    start([], everyRight, []);
    const user = await open("/roads");
    await user.click(await screen.findByRole("button", { name: "Teach from one of your rides" }));
    expect(await screen.findByText(/You have sent no ride yet/)).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Cancel" }));
    expect(await screen.findByRole("button", { name: "Teach from one of your rides" })).toBeVisible();
  });
});
