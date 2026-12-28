import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { StaffMember } from "./StaffPage.tsx";

const all = ["staff.view", "staff.change", "roles.view", "roles.give"];
const roles = {
  permissions: [],
  roles: [
    { id: "r1", name: "Reviewer", permissions: [], isOwner: false, people: 1, version: 1 },
    { id: "r2", name: "Support", permissions: [], isOwner: false, people: 0, version: 1 },
  ],
};

const person = (number: number, more: Partial<StaffMember> = {}): StaffMember => ({
  accountId: `p${number}`,
  name: `Person ${number}`,
  number: "+8801700000001",
  state: "Active",
  roles: [],
  joinedAt: "2027-01-01T00:00:00Z",
  lastSignedInAt: null,
  ...more,
});

const start = (people: StaffMember[], permissions = all) =>
  new FakeServer(permissions)
    .on("GET /admin/staff", () => ({ items: people, hasMore: false }))
    .on("GET /admin/roles", () => roles);

describe("the team", () => {
  it("can be empty", async () => {
    start([]);
    await open("/staff");

    expect(await screen.findByText("Nobody is on the team yet.")).toBeVisible();
  });

  it("shows 100 people in pages", async () => {
    const people = Array.from({ length: 100 }, (_, index) => person(index));
    const server = start([]).on("GET /admin/staff", ({ query }) =>
      query.get("after") === "p49"
        ? { items: people.slice(50), hasMore: false }
        : { items: people.slice(0, 50), hasMore: true },
    );
    const user = await open("/staff");

    await user.click(await screen.findByRole("button", { name: "Show more" }));

    await waitFor(() => expect(screen.getAllByRole("row")).toHaveLength(101));
    expect(screen.queryByRole("button", { name: "Show more" })).toBeNull();
    expect(server.sent("GET /admin/staff")).toHaveLength(2);
  });

  it("keeps the first page when the next one fails", async () => {
    start([]).on("GET /admin/staff", ({ query }) =>
      query.has("after")
        ? new Refusal(400, { code: "request.wrong_format" })
        : { items: [person(1)], hasMore: true },
    );
    const user = await open("/staff");

    await user.click(await screen.findByRole("button", { name: "Show more" }));

    expect(await screen.findByRole("alert")).toBeVisible();
    expect(screen.getByText("Person 1")).toBeVisible();
  });

  it("shows only reading to a person who may only read", async () => {
    start([person(1, { roles: ["r1"] })], ["staff.view"]);
    await open("/staff");

    expect(await screen.findByText("Person 1")).toBeVisible();
    expect(screen.queryByRole("columnheader", { name: "Actions" })).toBeNull();
    expect(screen.queryByRole("columnheader", { name: "Roles" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Invite a person" })).toBeNull();
  });

  it("gives a link for an invited person", async () => {
    const write = vi.fn();
    const server = start([]).on("POST /admin/staff", () => ({
      token: "abc",
      endsAt: "2027-01-02T00:00:00Z",
    }));
    const user = await open("/staff");
    vi.spyOn(navigator.clipboard, "writeText").mockImplementation(write);

    await user.click(await screen.findByRole("button", { name: "Invite a person" }));
    const dialog = screen.getByRole("dialog");
    await user.type(within(dialog).getByLabelText("Name"), "Karim");
    await user.type(within(dialog).getByLabelText("Phone number"), "01700000002");
    await user.type(within(dialog).getByLabelText("Reason"), "New reviewer");
    await user.click(within(dialog).getByRole("button", { name: "Invite a person" }));
    await user.click(await screen.findByRole("button", { name: "Copy the link" }));

    expect(write).toHaveBeenCalledWith("http://localhost:3000/join#abc");
    expect(await screen.findByText("The link is copied.")).toBeVisible();
    expect(server.sent("POST /admin/staff")[0]?.body).toEqual({
      name: "Karim",
      number: "01700000002",
      reason: "New reviewer",
    });
    await user.click(screen.getByRole("button", { name: "Close" }));
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("sends only the roles that changed, and not again after a stop halfway", async () => {
    let isBroken = true;
    const server = start([person(1, { roles: ["r1"] })])
      .on("POST /admin/roles/take", () => undefined)
      .on("POST /admin/roles/give", () =>
        isBroken ? new Refusal(403, { code: "roles.beyond_own" }) : undefined,
      );
    const user = await open("/staff");

    await user.click(await screen.findByRole("button", { name: "Roles of Person 1" }));
    await user.click(await screen.findByLabelText("Reviewer"));
    await user.click(screen.getByLabelText("Support"));
    await user.click(screen.getByRole("button", { name: "Save" }));
    expect(await screen.findByRole("alert")).toHaveTextContent(
      "You can only give access that you have yourself.",
    );
    isBroken = false;
    await user.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/roles/take")).toHaveLength(1);
    expect(server.sent("POST /admin/roles/give").at(-1)?.body).toMatchObject({
      roleId: "r2",
      accountId: "p1",
    });
  });

  it("blocks a person, and invites a blocked one again", async () => {
    const server = start([person(1), person(2, { state: "Blocked" })])
      .on("POST /admin/staff/block", () => undefined)
      .on("POST /admin/staff/reset", () => ({ token: "new", endsAt: "2027-01-02T00:00:00Z" }));
    const user = await open("/staff");

    await user.click(await screen.findByRole("button", { name: "Block Person 1" }));
    await user.type(screen.getByLabelText("Reason"), "Left");
    await user.click(screen.getByRole("button", { name: "Block" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/staff/block")[0]?.body).toEqual({ accountId: "p1", reason: "Left" });
    expect(screen.queryByRole("button", { name: "Block Person 2" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Roles of Person 2" })).toBeNull();

    await user.click(screen.getByRole("button", { name: "New invitation for Person 2" }));
    await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "New invitation" }));
    expect(await screen.findByText(/join#new/)).toBeVisible();
  });
});
