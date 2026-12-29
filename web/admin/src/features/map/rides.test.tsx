import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { startWithDangers } from "@/testing/dangers.ts";
import { open } from "@/testing/server.tsx";
import type { RideWeek } from "./RidesPage.tsx";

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

const start = (weeks: RideWeek[]) => startWithDangers([]).on("GET /admin/ride-weeks", () => weeks);

describe("rides", () => {
  it("shows how well the warnings worked each week", async () => {
    start([week(), week({ from: "2026-12-27", batteryPercentAnHour: null, failedRides: 0 })]);
    await open("/rides");
    const table = await screen.findByRole("region", { name: "Rides" });
    const [, newest, older] = within(table).getAllByRole("row");
    expect(newest?.textContent).toBe("Jan 3, 2027403 (7.5%)1,200125421.5107.5%");
    expect(older).toHaveTextContent("Not measured");
    expect(older).toHaveTextContent("0 (0%)");
  });

  it("says when no ride was reported", async () => {
    start([]);
    await open("/rides");
    expect(await screen.findByText("No ride has sent its counts yet.")).toBeVisible();
  });
});
