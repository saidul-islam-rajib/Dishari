import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { EmergencyNumber } from "./numbers.ts";

const hospital: EmergencyNumber = {
  id: "n1",
  kind: "Hospital",
  office: "Invented hospital",
  number: "01000000001",
  source: "Called by the team",
  hours: { from: "09:00:00", to: "17:00:00" },
  place: 2,
  roads: [],
  checkedAt: "2027-01-01T00:00:00Z",
  needsCheck: false,
  version: 4,
};

const rights = ["emergency_numbers.view", "emergency_numbers.change"];
const start = (numbers: EmergencyNumber[], permissions = rights) =>
  new FakeServer(permissions)
    .on("GET /admin/numbers", () => numbers)
    .on("PUT /admin/numbers", () => hospital)
    .on("POST /admin/numbers/check", () => hospital)
    .on("POST /admin/numbers/remove", () => undefined);

const card = async (name = hospital.office) => within(await screen.findByRole("article", { name }));

describe("emergency numbers", () => {
  it("can be empty", async () => {
    start([]);
    await open("/numbers");

    expect(await screen.findByText("There are no emergency numbers yet.")).toBeVisible();
    expect(screen.queryByText(/must be checked/)).toBeNull();
  });

  it("show who to call, when, and the last check", async () => {
    start([hospital, { ...hospital, id: "n2", office: "Always there", hours: null }]);
    await open("/numbers");

    const shown = await card();
    expect(shown.getByText("Hospital, 01000000001")).toBeVisible();
    expect(shown.getByText("Open from 09:00 to 17:00")).toBeVisible();
    expect(shown.getByText("Source: Called by the team")).toBeVisible();
    expect(shown.getByText("Checked")).toBeVisible();
    expect((await card("Always there")).getByText("Open day and night")).toBeVisible();
  });

  it("say which ones must be checked", async () => {
    start([
      { ...hospital, needsCheck: true },
      { ...hospital, id: "n2", office: "New office", checkedAt: null, needsCheck: true },
    ]);
    await open("/numbers");

    expect(
      await screen.findByText("2 numbers must be checked. Call them and press “It works”."),
    ).toBeVisible();
    expect((await card()).getByText("Check again")).toBeVisible();
    expect((await card("New office")).getByText("Never checked, so phones don't show it")).toBeVisible();
  });

  it("are read only without the right", async () => {
    start([hospital], ["emergency_numbers.view"]);
    await open("/numbers");

    expect((await card()).queryByRole("button")).toBeNull();
    expect(screen.queryByRole("button", { name: "New number" })).toBeNull();
  });

  it("are added with the keyboard alone", async () => {
    const server = start([]);
    const user = await open("/numbers");
    const press = async (name: string) => {
      const button = await screen.findByRole("button", { name });

      while (document.activeElement !== button) {
        await user.tab();
      }

      await user.keyboard("{Enter}");
    };
    await press("New number");
    await user.selectOptions(screen.getByLabelText("Kind"), "Police");
    await user.type(screen.getByLabelText("Office"), "Invented station");
    await user.type(screen.getByLabelText("Phone number"), "01000000002");
    await user.type(screen.getByLabelText("Where the number comes from"), "Its own page");
    await user.type(screen.getByLabelText("Reason"), "New");
    await press("Save");

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("PUT /admin/numbers")[0]?.body).toEqual({
      id: expect.any(String),
      kind: "Police",
      office: "Invented station",
      number: "01000000002",
      source: "Its own page",
      hours: null,
      place: 0,
      roads: [],
      version: 0,
      reason: "New",
    });
  });

  it("hold the roads of a road office", async () => {
    const office: EmergencyNumber = { ...hospital, kind: "RoadOffice", roads: ["Invented Road"] };
    const server = start([office]);
    const user = await open("/numbers");
    await user.click((await card()).getByRole("button", { name: "Change Invented hospital" }));
    await user.type(screen.getByLabelText("Roads it looks after"), "{Enter} Drawn Street {Enter}{Enter}");
    await user.type(screen.getByLabelText("Reason"), "New road");
    await user.click(screen.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("PUT /admin/numbers")[0]?.body).toMatchObject({
      roads: ["Invented Road", "Drawn Street"],
    });

    await user.click((await card()).getByRole("button", { name: "Change Invented hospital" }));
    await user.selectOptions(screen.getByLabelText("Kind"), "Police");
    expect(screen.queryByLabelText("Roads it looks after")).toBeNull();
  });

  it("are changed, and a refusal is shown at its field", async () => {
    let isRefused = true;
    const server = start([hospital]).on("PUT /admin/numbers", () =>
      isRefused ? new Refusal(409, { code: "emergency_numbers.known", field: "number" }) : hospital,
    );
    const user = await open("/numbers");
    await user.click((await card()).getByRole("button", { name: "Change Invented hospital" }));
    await user.clear(screen.getByLabelText("Closes at"));
    await user.type(screen.getByLabelText("Closes at"), "18:30");
    await user.type(screen.getByLabelText("Reason"), "Longer hours");
    await user.click(screen.getByRole("button", { name: "Save" }));
    expect(await screen.findByText("This number is in the list already.")).toBeVisible();
    expect(screen.getByLabelText("Phone number")).toBeInvalid();

    isRefused = false;
    await user.click(screen.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("PUT /admin/numbers")[1]?.body).toMatchObject({
      id: "n1",
      hours: { from: "09:00", to: "18:30" },
      place: 2,
      version: 4,
    });
  });

  it.each([
    ["It works: Invented hospital", "It works", "check"],
    ["Remove Invented hospital", "Remove", "remove"],
  ])("are sent on with a reason by %s", async (name, action, step) => {
    const server = start([hospital]);
    const user = await open("/numbers");
    await user.click((await card()).getByRole("button", { name }));
    const dialog = within(screen.getByRole("dialog"));
    await user.type(dialog.getByLabelText("Reason"), "Called today");
    await user.click(dialog.getByRole("button", { name: action }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent(`POST /admin/numbers/${step}`)[0]?.body).toEqual({
      id: "n1",
      version: 4,
      reason: "Called today",
    });
  });
});
