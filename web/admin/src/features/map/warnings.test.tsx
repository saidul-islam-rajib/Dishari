import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { condition, dangerType, startWithDangers } from "@/testing/dangers.ts";
import { open, Refusal } from "@/testing/server.tsx";

const rights = ["dangers.view", "danger_types.change", "conditions.change"];
const switchRoute = "PUT /admin/conditions";
const typeRoute = "PUT /admin/danger-types";
const limits = { default: 60, minimum: 30, maximum: 1440 };

const start = (permissions = rights) =>
  startWithDangers([], permissions)
    .on("GET /admin/conditions", () => [
      condition("rain"),
      condition("fog", { on: true, endsAt: "2027-01-01T10:00:00Z", version: 2 }),
    ])
    .on("GET /admin/danger-types", () => [
      dangerType("pothole"),
      dangerType("road_block", { endsAfterMinutes: 60, endsAfterLimits: limits, version: 4 }),
      dangerType("open_manhole", { closedByVisit: true, recheckAfterHours: 24, recheckAfterLimits: limits }),
    ]);

describe("conditions", () => {
  it("switches rain on for a while", async () => {
    const server = start().on(switchRoute, () => condition("rain", { on: true }));
    const user = await open("/warnings");
    const card = await screen.findByRole("article", { name: "Rain" });
    expect(card).toHaveTextContent("Off");
    await user.click(within(card).getByRole("button", { name: "Switch on: Rain" }));
    const minutes = screen.getByLabelText("How many minutes");
    expect(minutes).toHaveValue(60);
    await user.clear(minutes);
    await user.type(minutes, "90");
    await user.type(screen.getByLabelText("Reason"), "It rains");
    await user.click(screen.getByRole("button", { name: "Switch on" }));

    await waitFor(() =>
      expect(server.sent(switchRoute)[0]?.body).toEqual({
        key: "rain",
        on: true,
        minutes: 90,
        version: 0,
        reason: "It rains",
      }),
    );
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("GET /admin/conditions").length).toBeGreaterThan(1);
  });

  it("switches fog off, or changes its time", async () => {
    const server = start().on(switchRoute, () => condition("fog"));
    const user = await open("/warnings");
    const card = await screen.findByRole("article", { name: /fog/i });
    expect(card).toHaveTextContent(/On until Jan 1, 2027/);
    expect(within(card).getByRole("button", { name: /^Change the time of/ })).toBeVisible();
    await user.click(within(card).getByRole("button", { name: /^Switch off/ }));
    expect(screen.queryByLabelText("How many minutes")).toBeNull();
    await user.type(screen.getByLabelText("Reason"), "It is clear");
    await user.click(screen.getByRole("button", { name: "Switch off" }));

    await waitFor(() =>
      expect(server.sent(switchRoute)[0]?.body).toMatchObject({ on: false, minutes: null, version: 2 }),
    );
  });

  it("shows a wrong time beside its field", async () => {
    start().on(
      switchRoute,
      () =>
        new Refusal(400, {
          code: "conditions.wrong_time",
          field: "minutes",
          details: { minimum: 10, maximum: 720 },
        }),
    );
    const user = await open("/warnings");
    await user.click(await screen.findByRole("button", { name: "Switch on: Rain" }));
    await user.click(screen.getByRole("button", { name: "Switch on" }));

    expect(await screen.findByText("Choose from 10 to 720 minutes.")).toBeVisible();
    expect(screen.getByLabelText("How many minutes")).toBeInvalid();
  });
});

describe("danger types", () => {
  it("switches a type off and changes its time", async () => {
    const server = start().on(typeRoute, () => dangerType("road_block"));
    const user = await open("/warnings");
    const card = await screen.findByRole("article", { name: "Temporary road block" });
    expect(card).toHaveTextContent("Ends by itself after 60 minutes.");
    await user.click(within(card).getByRole("button"));
    expect(screen.queryByLabelText("Check again after how many hours")).toBeNull();
    await user.click(screen.getByLabelText("Warn riders about this type"));
    const minutes = screen.getByLabelText("Ends by itself after how many minutes");
    await user.clear(minutes);
    await user.type(minutes, "45");
    await user.type(screen.getByLabelText("Reason"), "Too many");
    await user.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() =>
      expect(server.sent(typeRoute)[0]?.body).toEqual({
        key: "road_block",
        on: false,
        endsAfterMinutes: 45,
        recheckAfterHours: null,
        version: 4,
        reason: "Too many",
      }),
    );
  });

  it("tells what is special about a type, and when it is off", async () => {
    start().on("GET /admin/danger-types", () => [
      dangerType("open_manhole", {
        closedByVisit: true,
        recheckAfterHours: 24,
        type: { ...dangerType("open_manhole").type, on: false },
      }),
    ]);
    await open("/warnings");

    expect(await screen.findByRole("article", { name: /manhole/ })).toHaveTextContent(
      /Checked again after 24 hours. Can only be closed after a visit.Off/,
    );
  });

  it("only shows them to people without the rights to change", async () => {
    start(["dangers.view"]);
    await open("/warnings");

    expect(await screen.findByRole("article", { name: "Pothole" })).toBeVisible();
    expect(await screen.findByRole("article", { name: "Rain" })).toBeVisible();
    expect(screen.queryByRole("button", { name: /^(Change|Switch)/ })).toBeNull();
  });

  it("shows one part when the other can't be read", async () => {
    start().on("GET /admin/conditions", () => new Refusal(400, { code: "request.unexpected" }));
    await open("/warnings");

    expect(await screen.findByRole("article", { name: "Pothole" })).toBeVisible();
    expect(await screen.findByRole("alert")).toHaveTextContent("Something went wrong");
  });
});
