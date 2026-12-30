import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { RiderAccount, TeamPerson, TeamRider, WorkPhoto, WorkPhotoList } from "./papers.ts";

const rights = ["papers.check", "riders.decide"];

const jamal: WorkPhoto = {
  accountId: "a1",
  name: "Jamal Uddin",
  vehicle: "Motorbike",
  needsHelmet: true,
  picture: "new",
  facePicture: "face",
  sentAt: "2027-01-01T05:00:00Z",
  goodUntil: "2027-01-02",
  note: "My helmet is black",
  refusedInARow: 1,
};

const karim: WorkPhoto = {
  ...jamal,
  accountId: "a2",
  name: "Karim Ali",
  vehicle: "Car",
  needsHelmet: false,
  picture: "car",
  facePicture: null,
  note: null,
  refusedInARow: 0,
};

const refusal = (key: string, name: string, more = {}) => ({
  key,
  needsNote: false,
  closesWork: false,
  onlyWithHelmet: false,
  texts: { en: name },
  ...more,
});

const refusals: WorkPhotoList["refusals"] = [
  refusal("no_helmet", "No helmet", { onlyWithHelmet: true }),
  refusal("other_person", "Another person", { closesWork: true }),
];

const card = async (name: string) => within(await screen.findByRole("region", { name }));

describe("photos before work", () => {
  const start = (waiting: WorkPhoto[] = [jamal, karim]) =>
    new FakeServer(rights)
      .on("GET /admin/work-photos", () => ({ waiting, refusals }))
      .on("POST /admin/papers/picture", () => new Response("picture"))
      .on("POST /admin/work-photos/accept", () => ({}))
      .on("POST /admin/work-photos/refuse", () => ({}));

  it("say so when nobody waits", async () => {
    start([]);
    await open("/work-photos");
    expect(await screen.findByText("No photo is waiting.")).toBeVisible();
  });

  it("show what to look for and both pictures side by side when asked", async () => {
    const server = start();
    const user = await open("/work-photos");
    const shown = await card("Jamal Uddin");
    expect(shown.getByText("Check face and helmet")).toBeVisible();
    expect(shown.getByText("My helmet is black")).toBeVisible();
    expect(shown.getByText("Refused before: 1")).toBeVisible();
    expect((await card("Karim Ali")).getByText("Check the face")).toBeVisible();
    expect(server.sent("POST /admin/papers/picture")).toHaveLength(0);

    await user.click(shown.getByRole("button", { name: "Show the pictures: Jamal Uddin" }));
    expect(await shown.findByAltText("Jamal Uddin, New photo")).toBeVisible();
    expect(shown.getByAltText("Jamal Uddin, Photo from the papers")).toBeVisible();
  });

  it("are accepted with the picture that was seen", async () => {
    const server = start();
    const user = await open("/work-photos");
    await user.click((await card("Jamal Uddin")).getByRole("button", { name: /^Accept/ }));
    await waitFor(() => expect(server.sent("GET /admin/work-photos")).toHaveLength(2));
    expect(server.sent("POST /admin/work-photos/accept")[0]?.body).toEqual({
      accountId: "a1",
      picture: "new",
    });
  });

  it("offer only reasons that fit the vehicle", async () => {
    const server = start();
    const user = await open("/work-photos");
    await user.click((await card("Karim Ali")).getByRole("button", { name: "Ask for a new one: Karim Ali" }));
    const dialog = within(screen.getByRole("dialog"));
    expect(dialog.queryByRole("option", { name: "No helmet" })).toBeNull();
    await user.click(dialog.getByRole("button", { name: "Ask for a new one" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/work-photos/refuse")[0]?.body).toEqual({
      accountId: "a2",
      picture: "car",
      refusal: "other_person",
      note: null,
    });
  });

  it("tell when somebody else was faster", async () => {
    start().on("POST /admin/work-photos/accept", () => new Refusal(409, { code: "work_photos.decided" }));
    const user = await open("/work-photos");
    await user.click((await card("Jamal Uddin")).getByRole("button", { name: /^Accept/ }));
    expect(await screen.findByText("Somebody decided this photo meanwhile.")).toBeVisible();
  });
});

const row: RiderAccount = {
  accountId: "a1",
  name: "Jamal Uddin",
  vehicle: "Motorbike",
  plate: "Dhaka Metro LA 21-4587",
  city: "Dhaka",
  state: "Approved",
  mayRide: true,
  openedAt: "2027-01-01T03:00:00Z",
};

const rider: TeamRider = {
  city: "Dhaka",
  invitedBy: null,
  state: "Approved",
  reason: null,
  openedAt: "2027-01-01T03:00:00Z",
  sentAt: null,
  lessonPassedAt: "2027-01-01T04:30:00Z",
  vehicles: [],
  steps: [],
  goodUntil: null,
  canBeApproved: false,
  work: { state: "None", goodUntil: "2027-01-08", offReason: null },
};

const person = (work: TeamRider["work"] = rider.work): TeamPerson => ({
  accountId: "a1",
  name: "Jamal Uddin",
  isWoman: null,
  rider: { ...rider, work },
  papers: [],
});

describe("rider accounts", () => {
  const start = (permissions = rights, items = [row]) =>
    new FakeServer(permissions)
      .on("GET /admin/riders", () => ({ items, hasMore: false }))
      .on("GET /admin/papers/words", () => ({ papers: [], refusals: [] }))
      .on("POST /admin/papers/open", () => person())
      .on("POST /admin/work-photos/switch", () =>
        person({ state: "None", goodUntil: "2027-01-08", offReason: "Burned face" }),
      );

  it("are found by number plate and state", async () => {
    const server = start();
    const user = await open("/rider-accounts");
    expect(await screen.findByText("Motorbike, Dhaka Metro LA 21-4587, Dhaka")).toBeVisible();

    await user.type(screen.getByLabelText("Number plate"), " LA 21 ");
    await user.click(screen.getByRole("button", { name: "Find" }));
    await user.selectOptions(screen.getByLabelText("State"), "Stopped");

    await waitFor(() =>
      expect(Object.fromEntries(server.sent("GET /admin/riders").at(-1)?.query ?? [])).toEqual({
        plate: "LA 21",
        state: "Stopped",
      }),
    );
  });

  it("say so when no rider fits", async () => {
    start(rights, []);
    await open("/rider-accounts");
    expect(await screen.findByText("No rider fits.")).toBeVisible();
  });

  it("can work without photos after a reason was written", async () => {
    const server = start();
    const user = await open("/rider-accounts");
    await user.click(await screen.findByRole("button", { name: /Jamal Uddin/ }));
    expect(await screen.findByText("8 January 2027")).toBeVisible();

    await user.click(await screen.findByRole("button", { name: "Stop asking Jamal Uddin for photos" }));
    const dialog = within(screen.getByRole("dialog"));
    await user.type(dialog.getByRole("textbox"), "Burned face");
    await user.click(dialog.getByRole("button", { name: "Stop asking for photos" }));

    expect(await screen.findByText("This rider is not asked for photos. Reason: Burned face")).toBeVisible();
    expect(server.sent("POST /admin/work-photos/switch")[0]?.body).toEqual({
      accountId: "a1",
      isOn: false,
      reason: "Burned face",
    });
    expect(screen.getByRole("button", { name: "Ask Jamal Uddin for photos again" })).toBeVisible();
  });

  it("show the photo days without the switch to a member who only checks papers", async () => {
    start(["papers.check"]);
    const user = await open("/rider-accounts");
    await user.click(await screen.findByRole("button", { name: /Jamal Uddin/ }));
    expect(await screen.findByText("None sent yet")).toBeVisible();
    expect(screen.queryByRole("button", { name: /^Stop asking/ })).toBeNull();
  });
});
