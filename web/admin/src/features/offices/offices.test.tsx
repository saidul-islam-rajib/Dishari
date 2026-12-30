import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { Office, OfficeVisit } from "./offices.ts";

const office: Office = {
  id: "o1",
  name: "Invented office",
  address: "1 Invented Road",
  hours: [
    { day: "Sunday", from: "09:00:00", to: "13:00:00" },
    { day: "Sunday", from: "14:00:00", to: "17:00:00" },
  ],
  closedOn: ["2027-02-21"],
  visitsAtOnce: 2,
  version: 3,
};

const visit: OfficeVisit = {
  id: "v1",
  number: 101,
  accountId: "a1",
  office: "Invented office",
  startsAt: "2027-01-01T05:00:00Z",
  state: "Booked",
  about: "My papers",
  reason: null,
};

const rights = ["support_visits.manage", "support_offices.change"];
const card = async (name: string) => within(await screen.findByRole("article", { name }));

describe("support offices", () => {
  const start = (offices: Office[], permissions = rights) =>
    new FakeServer(permissions)
      .on("GET /admin/offices", () => offices)
      .on("PUT /admin/offices", () => office);

  it("show their hours, and which one can't be booked", async () => {
    start(
      [office, { ...office, id: "o2", name: "Empty office", hours: [], closedOn: [] }],
      rights.slice(0, 1),
    );
    await open("/offices");

    const shown = await card(office.name);
    expect(shown.getByText("Sunday: 14:00 to 17:00")).toBeVisible();
    expect(shown.getByText("Closed on 21 February 2027")).toBeVisible();
    expect(shown.queryByRole("button")).toBeNull();
    expect((await card("Empty office")).getByText("No opening hours, so nobody can book")).toBeVisible();
    expect(screen.queryByRole("button", { name: "New office" })).toBeNull();
  });

  it("are added with hours and closed days", async () => {
    const server = start([]);
    const user = await open("/offices");
    expect(await screen.findByText("There is no support office yet.")).toBeVisible();
    await user.click(screen.getByRole("button", { name: "New office" }));
    await user.type(screen.getByLabelText("Name"), "Invented office");
    await user.type(screen.getByLabelText("Address"), "1 Invented Road");
    await user.click(screen.getByRole("button", { name: "Add opening hours" }));
    await user.selectOptions(screen.getByLabelText("Day"), "Monday");
    await user.click(screen.getByRole("button", { name: "Add a closed day" }));
    await user.type(screen.getByLabelText("Closed on"), "2027-02-21");
    await user.type(screen.getByLabelText("Reason"), "New");
    await user.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("PUT /admin/offices")[0]?.body).toEqual({
      id: expect.any(String),
      name: "Invented office",
      address: "1 Invented Road",
      visitsAtOnce: 1,
      hours: [{ day: "Monday", from: "09:00", to: "17:00" }],
      closedOn: ["2027-02-21"],
      version: 0,
      reason: "New",
    });
  });

  it("lose hours and closed days, and say when a visit would be outside", async () => {
    let isRefused = true;
    const server = start([office]).on("PUT /admin/offices", () =>
      isRefused ? new Refusal(409, { code: "offices.visits_outside", details: { count: 2 } }) : office,
    );
    const user = await open("/offices");
    await user.click((await card(office.name)).getByRole("button", { name: "Change Invented office" }));
    await user.click(screen.getAllByRole("button", { name: "Remove these hours" })[0] as HTMLElement);
    await user.click(screen.getByRole("button", { name: "Remove this closed day" }));
    await user.type(screen.getByLabelText("Reason"), "Less people");
    await user.click(screen.getByRole("button", { name: "Save" }));
    expect(await screen.findByText(/2 booked visits would be outside/)).toBeVisible();

    isRefused = false;
    await user.click(screen.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("PUT /admin/offices")[1]?.body).toMatchObject({
      hours: [{ day: "Sunday", from: "14:00", to: "17:00" }],
      closedOn: [],
      version: 3,
    });
  });
});

describe("office visits", () => {
  const start = (visits: OfficeVisit[]) =>
    new FakeServer(rights)
      .on("GET /admin/office-visits", () => visits)
      .on("POST /admin/office-visits/finish", () => undefined)
      .on("POST /admin/office-visits/cancel", () => undefined);

  it("show who comes, and keep who came or not", async () => {
    const server = start([visit, { ...visit, id: "v2", number: 102, state: "Came", about: null }]);
    const user = await open("/office-visits");
    const booked = await card("Visit 101");
    expect(booked.getByText("My papers")).toBeVisible();
    await user.click(booked.getByRole("button", { name: "Came" }));
    await user.click((await card("Visit 102")).getByRole("button", { name: "Didn't come" }));

    await waitFor(() =>
      expect(server.sent("POST /admin/office-visits/finish").map(({ body }) => body)).toEqual([
        { id: "v1", came: true },
        { id: "v2", came: false },
      ]),
    );
  });

  it("say when it is too early, and cancel with a reason", async () => {
    const server = start([visit]).on(
      "POST /admin/office-visits/finish",
      () => new Refusal(409, { code: "offices.not_yet" }),
    );
    const user = await open("/office-visits");
    await user.click((await card("Visit 101")).getByRole("button", { name: "Came" }));
    expect(await screen.findByText("This visit hasn't started yet.")).toBeVisible();

    await user.click((await card("Visit 101")).getByRole("button", { name: "Cancel visit 101" }));
    const dialog = within(await screen.findByRole("dialog"));
    await user.type(dialog.getByLabelText("Reason"), "Water in the office");
    await user.click(dialog.getByRole("button", { name: "Cancel the visit" }));
    await waitFor(() =>
      expect(server.sent("POST /admin/office-visits/cancel")[0]?.body).toEqual({
        id: "v1",
        reason: "Water in the office",
      }),
    );
  });

  it("can be read for another day, and a cancelled one can't change", async () => {
    let day: string | null = null;
    new FakeServer(rights).on("GET /admin/office-visits", ({ query }) => {
      day = query.get("day");
      return day ? [{ ...visit, state: "CancelledByOffice", reason: "Water" }] : [];
    });
    const user = await open("/office-visits");
    expect(await screen.findByText("Nobody booked a visit for this day.")).toBeVisible();
    await user.type(screen.getByLabelText("Day"), "2027-01-01");

    const shown = await card("Visit 101");
    expect(shown.getByText("Reason: Water")).toBeVisible();
    expect(shown.queryByRole("button")).toBeNull();
    expect(day).toBe("2027-01-01");
  });
});
