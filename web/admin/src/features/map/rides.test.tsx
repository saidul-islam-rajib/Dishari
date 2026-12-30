import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { startWithDangers } from "@/testing/dangers.ts";
import { open } from "@/testing/server.tsx";
import type { RideWeek } from "./RidesPage.tsx";
import type { RideSpeeds } from "./Slowing.tsx";

const week = (more: Partial<RideWeek> = {}): RideWeek => ({
  from: "2027-01-03",
  rides: 40,
  failedRides: 3,
  minutes: 1200,
  pausedSeconds: 90,
  noMapSeconds: 600,
  warnings: 100,
  repeats: 20,
  late: 5,
  beeps: 4,
  failures: 2,
  batteryPercentAnHour: 7.5,
  ...more,
});

const group = { passes: 0, speedKmh: null, dropKmh: null };
const slowing = (more: Partial<RideSpeeds> = {}): RideSpeeds => ({
  from: "2027-01-03",
  comparison: { effect: "TooEarly", difference: null, margin: null },
  leastPasses: 100,
  leastKinds: 3,
  hasEnoughKinds: false,
  warned: group,
  late: group,
  silent: group,
  vehicles: [],
  phones: [],
  ...more,
});

const start = (weeks: RideWeek[], speeds: Partial<RideSpeeds> = {}) =>
  startWithDangers([])
    .on("GET /admin/ride-weeks", () => weeks)
    .on("GET /admin/ride-speeds", () => slowing(speeds));

describe("rides", () => {
  it("shows how well the warnings worked each week", async () => {
    start([week(), week({ from: "2026-12-27", batteryPercentAnHour: null, failedRides: 0 })]);
    await open("/rides");
    const table = await screen.findByRole("region", { name: "Rides" });
    const [, newest, older] = within(table).getAllByRole("row");
    expect(newest?.textContent).toBe("3 January 2027403 (7.5%)1,200125421.5107.5%");
    expect(older).toHaveTextContent("Not measured");
    expect(older).toHaveTextContent("0 (0%)");
  });

  it("says when no ride was reported", async () => {
    start([]);
    await open("/rides");
    expect(await screen.findByText("No ride has sent its counts yet.")).toBeVisible();
    expect(await screen.findByText(/too early to say. At least 100 passed dangers/)).toBeVisible();
    expect(screen.getByText(/fewer than 3 kinds of vehicles or phones/)).toBeVisible();
    expect(screen.getAllByText("No ride has named it yet.")).toHaveLength(2);
  });

  it("shows that warnings slow riders down, by vehicle and by phone", async () => {
    const warned = { passes: 1200, speedKmh: 42.25, dropKmh: 14 };
    const kind = { rides: 7, warned, silent: group };
    start([], {
      comparison: { effect: "Slower", difference: 11.96, margin: 1.2 },
      hasEnoughKinds: true,
      warned,
      vehicles: [{ ...kind, name: "Cng" }],
      phones: [{ ...kind, name: "Invented One" }],
    });
    await open("/rides");
    expect(await screen.findByText(/slowed down by 12 km\/h more .* give or take 1.2/)).toBeVisible();
    expect(screen.queryByText(/fewer than/)).toBeNull();
    const row = (region: string, at: number) =>
      within(screen.getByRole("region", { name: region })).getAllByRole("row")[at]?.textContent;
    expect(row("Riders", 1)).toBe("With a warning1,20042.3 km/h14 km/h");
    expect(row("By vehicle", 1)).toBe("CNG714 km/hNot measured");
    expect(row("By phone", 1)).toBe("Invented One714 km/hNot measured");
  });

  it.each([
    ["NoDifference", /No clear difference. .* differ by 2 km\/h/],
    ["Faster", /slowed down less .* difference is 2 km\/h/],
  ] as const)("says it openly when warnings do not help: %s", async (effect, text) => {
    start([], { comparison: { effect, difference: -2, margin: 1 } });
    await open("/rides");
    expect(await screen.findByText(text)).toBeVisible();
  });
});
