import { act, fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import { findPlace, findShiftHours, type RoutePoint, readGpx } from "./route.ts";
import { readFacts } from "./videoTime.ts";

const start = Date.parse("2027-01-01T04:00:00Z");
const hour = 3_600_000;
const metre = 1 / 111_195;

const gpx = (points: string) =>
  `<gpx xmlns="http://www.topografix.com/GPX/1/1"><trk><trkseg>${points}</trkseg></trk></gpx>`;

const point = (seconds: number, more = "") =>
  `<trkpt lat="${23.8 + seconds * 10 * metre}" lon="90.4"><time>${new Date(start + seconds * 1000).toISOString()}</time>${more}</trkpt>`;

const line = (seconds: number) => gpx(Array.from({ length: seconds + 1 }, (_, at) => point(at)).join(""));

function box(name: string, content: Uint8Array<ArrayBuffer>) {
  const head = new Uint8Array(8);
  new DataView(head.buffer).setUint32(0, content.length + 8);
  head.set(new TextEncoder().encode(name), 4);
  return new Uint8Array([...head, ...content]);
}

function movie(filmedAt: number | null, seconds: number, isLong = false) {
  const header = new Uint8Array(isLong ? 40 : 32);
  const view = new DataView(header.buffer);
  const written = filmedAt === null ? 0 : filmedAt / 1000 + 2_082_844_800;

  if (isLong) {
    view.setUint8(0, 1);
    view.setBigUint64(4, BigInt(written));
    view.setUint32(20, 600);
    view.setBigUint64(24, BigInt(seconds * 600));
  } else {
    view.setUint32(4, written);
    view.setUint32(12, 600);
    view.setUint32(16, seconds * 600);
  }

  const content = [
    ...box("ftyp", new Uint8Array(12)),
    ...box("moov", new Uint8Array([...box("abcd", new Uint8Array(9)), ...box("mvhd", header)])),
  ];
  return new File([new Uint8Array(content)], "ride.mp4", { type: "video/mp4" });
}

const settings = {
  "maps.provider": "test",
  "maps.start_latitude": "23.8",
  "maps.start_longitude": "90.4",
  "maps.start_zoom": "12",
  "uploads.part_mb": "0.0001",
};

const ride = {
  id: "ride",
  startedAt: new Date(start).toISOString(),
  points: Array.from({ length: 61 }, (_, second) => ({
    atMs: second * 1000,
    latitude: 23.8 + second * 10 * metre,
    longitude: 90.4,
    accuracyMetres: 5,
    speed: 10,
    direction: 0,
    pretended: false,
  })),
  bumps: [
    { atMs: 5000, speed: 10, strength: 8, startsDown: true, shape: [1] },
    { atMs: 20_000, speed: 10, strength: 9, startsDown: false, shape: [2] },
  ],
};

function startServer() {
  return new FakeServer(["rides.record"])
    .on("GET /settings", () => settings)
    .on("GET /rides", () => ({ items: [{ id: "ride", startedAt: ride.startedAt }], hasMore: false }))
    .on("GET /rides/ride", () => ride)
    .on("POST /rides", () => ({}))
    .on("POST /uploads", () => ({ state: "Open", kept: [] }))
    .on("POST /uploads/finish", () => ({}));
}

async function choose(file: File, route: File | "ride") {
  const user = await open("/films");
  await user.upload(await screen.findByLabelText("Video"), file);
  await user.selectOptions(
    await screen.findByLabelText("Route of the ride"),
    route === "ride" ? "ride" : "file",
  );

  if (route !== "ride") {
    await user.upload(await screen.findByLabelText("GPX file"), route);
  }

  return user;
}

const gpxFile = (text: string) => new File([text], "ride.gpx");

function goTo(seconds: number) {
  const video = screen.getByLabelText("ride.mp4");
  Object.defineProperty(video, "currentTime", { value: seconds, configurable: true });
  fireEvent.timeUpdate(video);
}

beforeEach(() => {
  vi.stubGlobal(
    "URL",
    Object.assign(URL, { createObjectURL: vi.fn(() => "blob:film"), revokeObjectURL: vi.fn() }),
  );
});

describe("the time inside a video", () => {
  it.each([false, true])("is read from both kinds of headers", async (isLong) => {
    expect(await readFacts(movie(start, 30, isLong))).toEqual({ filmedAt: start, length: 30_000 });
  });

  it("is unknown when the camera wrote none or the file is no video", async () => {
    expect(await readFacts(movie(null, 30))).toEqual({ filmedAt: null, length: 30_000 });
    expect(await readFacts(new Blob(["this is no video at all"]))).toEqual({ filmedAt: null, length: null });
    expect(await readFacts(new Blob([new Uint8Array(40)]))).toEqual({ filmedAt: null, length: null });
  });
});

describe("a route", () => {
  it("gives the place, speed and direction between two points", () => {
    const route = readGpx(line(10));
    const place = findPlace(route, start + 4500);
    expect(place?.latitude).toBeCloseTo(23.8 + 45 * metre, 7);
    expect(place?.speed).toBeCloseTo(10, 1);
    expect([place?.direction, place?.accuracyMetres]).toEqual([0, 10]);
    expect(findPlace(route, start)?.speed).toBeCloseTo(10, 1);
    expect(findPlace(route, start + 10_000)?.latitude).toBeCloseTo(23.8 + 100 * metre, 7);
    expect(findPlace(route, start - 1)).toBeUndefined();
    expect(findPlace(route, start + 10_001)).toBeUndefined();
  });

  it("uses what the file says about speed and accuracy, and leaves out broken points", () => {
    const own = "<hdop>1.4</hdop><extensions><speed>12</speed></extensions>";
    const route = readGpx(
      gpx(`${point(1, own)}${point(0, own)}<trkpt lat="x" lon="1"/><trkpt lat="1" lon="1"/>`),
    );
    expect(route.map(({ at }) => at)).toEqual([start, start + 1000]);
    expect(route[0]).toMatchObject({ speed: 12, accuracyMetres: 7 });
  });

  it("has no place in a long gap", () => {
    const route = readGpx(gpx(point(0) + point(4) + point(9)));
    expect(findPlace(route, start + 2000)).toBeDefined();
    expect(findPlace(route, start + 5000)).toBeUndefined();
  });

  it("finds a camera clock that is hours away", () => {
    const route = readGpx(line(60)) as RoutePoint[];
    expect(findShiftHours(route, start + 1000, start + 50_000)).toBe(0);
    expect(findShiftHours(route, start + 6 * hour, start + 6 * hour + 50_000)).toBe(-6);
    expect(findShiftHours(route, start - 5.5 * hour, start - 5.5 * hour + 50_000)).toBe(5.5);
    expect(findShiftHours(route, start + 20 * hour, start + 20 * hour + 1000)).toBeUndefined();
    expect(findShiftHours(route, start + 1000, start + 61_000)).toBeUndefined();
    expect(findShiftHours([], start, start)).toBeUndefined();
  });
});

describe("a video from another camera", () => {
  it("is moved to the right time, marked and sent in parts", async () => {
    const server = startServer();
    const user = await choose(movie(start + 6 * hour + 10_000, 30), gpxFile(line(60)));
    expect(await screen.findByText(/clock was 6 hours away/)).toBeVisible();
    act(() => goTo(8));
    await user.click(screen.getByRole("button", { name: "Mark a hole here" }));
    act(() => goTo(12.5));
    await user.click(screen.getByRole("button", { name: "Mark a speed breaker here" }));
    act(() => goTo(20));
    await user.click(screen.getByRole("button", { name: "Mark a hole here" }));
    await user.click(screen.getByRole("button", { name: "Remove the mark at 0:20.0" }));
    const table = screen.getByRole("table");
    expect(within(table).getByText("0:08.0")).toBeVisible();
    expect(within(table).getByText("0:12.5")).toBeVisible();

    const uploads = new Set<string>();
    const send = globalThis.fetch;
    vi.stubGlobal("fetch", async (path: string, init: RequestInit) => {
      if (init.method === "PUT") {
        uploads.add(path);
        expect(new Headers(init.headers).get("Part-Fingerprint")).toMatch(/^[0-9a-f]{64}$/);
        return new Response("{}");
      }

      return send(path, init);
    });
    await user.click(screen.getByRole("button", { name: "Send the video" }));
    expect(await screen.findByText(/Its 2 marked places/)).toBeVisible();

    const sent = server.sent("POST /rides")[0]?.body as Record<string, unknown>;
    expect(sent).toMatchObject({
      startedAt: new Date(start).toISOString(),
      parts: [{ startedMs: 10_000, endedMs: 40_000 }],
      bumps: [
        { atMs: 18_000, startsDown: true, strength: 0 },
        { atMs: 22_500, startsDown: false, strength: 0 },
      ],
    });
    expect(sent.points).toHaveLength(51);
    const plan = server.sent("POST /uploads")[0]?.body as { bytes: number; partBytes: number };
    expect(uploads.size).toBe(Math.ceil(plan.bytes / plan.partBytes));
    expect(server.sent("POST /uploads/finish")).toHaveLength(1);

    await user.click(screen.getByRole("button", { name: "Bring in another video" }));
    expect(screen.getByLabelText("Video")).toHaveValue("");
  });

  it("brings the bumps of an own ride and can be sent when the browser can't play it", async () => {
    const server = startServer().on("POST /uploads", () => ({ state: "Received", kept: [] }));
    const user = await choose(movie(start + 2000, 10), "ride");
    fireEvent.error(await screen.findByLabelText("ride.mp4"));
    expect(await screen.findByText(/can't play the video/)).toBeVisible();
    expect(screen.getByText("0:03.0")).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Send the video" }));
    expect(await screen.findByText(/Its 1 marked places/)).toBeVisible();
    expect(server.sent("POST /rides")[0]?.body).toMatchObject({
      bumps: [{ atMs: 5000, strength: 8, shape: [1] }],
    });
    expect(server.sent("POST /uploads/finish")).toHaveLength(0);
  });

  it("asks for the time when the video has none, and says when it doesn't fit", async () => {
    startServer();
    const user = await choose(movie(null, 30), gpxFile(line(60)));
    expect(await screen.findByText(/doesn't say when it was filmed/)).toBeVisible();
    const field = screen.getByLabelText("Start of the video");
    fireEvent.change(field, { target: { value: "2027-02-01T10:00:00" } });
    expect(screen.getByText(/from different times/)).toBeVisible();
    expect(screen.getByRole("button", { name: "Mark a hole here" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Send the video" })).toBeDisabled();
    await user.selectOptions(screen.getByLabelText("Route of the ride"), "");
    expect(screen.queryByLabelText("Start of the video")).toBeNull();
  });

  it("can not be marked where the camera stood still or has no sure place", async () => {
    startServer();
    const still = gpx(point(0) + point(1).replace(/lat="[^"]*"/, 'lat="23.8"') + point(10) + point(11));
    await choose(movie(start, 11), gpxFile(still));
    expect(await screen.findByRole("button", { name: "Mark a hole here" })).toBeDisabled();
    act(() => goTo(5));
    expect(screen.getByText(/no sure place at this moment/)).toBeVisible();
  });

  it("explains a route without times and a refused video, and can be sent again", async () => {
    let isRefused = true;
    const server = startServer().on("POST /uploads", () =>
      isRefused
        ? new Refusal(400, { code: "uploads.too_large", details: { megabytes: 5 } })
        : { state: "Received", kept: [] },
    );
    const user = await choose(movie(start, 30), gpxFile("no route"));
    expect(await screen.findByText(/no route with times/)).toBeVisible();
    await user.selectOptions(screen.getByLabelText("Route of the ride"), "ride");
    await user.click(await screen.findByRole("button", { name: "Send the video" }));
    expect(await screen.findByRole("alert")).toBeVisible();
    isRefused = false;
    await user.click(screen.getByRole("button", { name: "Send the video" }));
    expect(await screen.findByText(/marked places/)).toBeVisible();
    const ids = server.sent("POST /uploads").map(({ body }) => (body as { id: string }).id);
    await waitFor(() => expect(new Set(ids).size).toBe(1));
  });
});
