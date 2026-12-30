import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { CheckRow, PaperWords, TeamPaper, TeamPerson, TeamRider } from "./papers.ts";

const rights = ["papers.check", "riders.decide"];

const words: PaperWords = {
  papers: [
    { key: "face", hasLastDay: false, texts: { en: { name: "Photo of your face", help: "" } } },
    { key: "driving_licence", hasLastDay: true, texts: { en: { name: "Driving licence", help: "" } } },
  ],
  refusals: [
    { key: "unclear", needsNote: false, texts: { en: "Hard to read" } },
    { key: "other", needsNote: true, texts: { en: "Something else" } },
  ],
};

const jamal: CheckRow = {
  accountId: "a1",
  name: "Jamal Uddin",
  vehicle: "Motorbike",
  city: "Dhaka",
  state: "Waiting",
  papers: 2,
  since: "2027-01-01T05:00:00Z",
};

const salma: CheckRow = {
  ...jamal,
  accountId: "a2",
  name: "Salma Khatun",
  vehicle: null,
  city: null,
  state: null,
};

const paper = (kind: string, more: Partial<TeamPaper> = {}): TeamPaper => ({
  id: `p-${kind}`,
  kind,
  vehicleId: null,
  state: "Waiting",
  number: null,
  lastDay: null,
  givenAt: "2027-01-01T04:00:00Z",
  refusal: null,
  pictures: [{ side: "Front", picture: `${kind}-front` }],
  othersWithNumber: 0,
  ...more,
});

const licence = paper("driving_licence", { number: "DK001", lastDay: "2030-01-01", othersWithNumber: 1 });

const rider: TeamRider = {
  city: "Dhaka",
  invitedBy: null,
  state: "Waiting",
  reason: null,
  openedAt: "2027-01-01T03:00:00Z",
  sentAt: "2027-01-01T05:00:00Z",
  lessonPassedAt: "2027-01-01T04:30:00Z",
  vehicles: [
    {
      vehicle: {
        id: "v1",
        kind: "Motorbike",
        brand: "Yamaha",
        model: "FZS",
        color: "Black",
        year: 2022,
        plate: "Dhaka Metro LA 21-4587",
        isOwn: false,
        isInUse: true,
      },
      othersWithPlate: 2,
    },
  ],
  steps: [],
  goodUntil: null,
  canBeApproved: false,
  work: null,
};

const person: TeamPerson = {
  accountId: "a1",
  name: "Jamal Uddin",
  isWoman: null,
  rider,
  papers: [paper("face"), licence],
};

const card = async (name: string) => within(await screen.findByRole("region", { name }));

function start(shown: TeamPerson = person, permissions = rights, rows = [jamal, salma]) {
  return new FakeServer(permissions)
    .on("GET /admin/papers", () => rows)
    .on("GET /admin/papers/words", () => words)
    .on("POST /admin/papers/open", () => shown)
    .on("POST /admin/papers/picture", () => new Response("picture"));
}

async function openPerson(name = "Jamal Uddin") {
  const user = await open("/papers");
  await user.click(await screen.findByRole("button", { name: new RegExp(name) }));
  return user;
}

describe("papers to check", () => {
  it("list riders and customers, and open nobody before a choice", async () => {
    const server = start();
    const user = await open("/papers");
    expect(await screen.findByText("Choose somebody who is waiting.")).toBeVisible();
    expect(await screen.findByText("New rider, Motorbike, Dhaka")).toBeVisible();
    expect(screen.getByText("Customer, National ID")).toBeVisible();

    await user.selectOptions(screen.getByLabelText("Show"), "Riders");
    expect(screen.queryByText("Salma Khatun")).toBeNull();
    await user.selectOptions(screen.getByLabelText("Show"), "National IDs of customers");
    expect(screen.queryByText("Jamal Uddin")).toBeNull();
    expect(server.sent("POST /admin/papers/open")).toHaveLength(0);
  });

  it("say so when nobody waits", async () => {
    start(person, rights, []);
    await open("/papers");
    expect(await screen.findByText("Nobody is waiting here.")).toBeVisible();
  });

  it("show what needs a closer look, and pictures only when asked", async () => {
    const server = start();
    const user = await openPerson();
    const shown = await card("Driving licence");
    expect(shown.getByText("DK001")).toBeVisible();
    expect(shown.getByText("1 January 2030")).toBeVisible();
    expect(shown.getByText("Same number on other accounts: 1")).toBeVisible();
    expect(screen.getByText("Same plate on other accounts: 2")).toBeVisible();
    expect(screen.getByText("Belongs to somebody else")).toBeVisible();
    expect(server.sent("POST /admin/papers/picture")).toHaveLength(0);

    await user.click(shown.getByRole("button", { name: "Show the pictures: Driving licence" }));
    expect(await screen.findByAltText("Driving licence, Front")).toBeVisible();
    expect(server.sent("POST /admin/papers/picture").map(({ body }) => body)).toEqual([
      { id: "driving_licence-front" },
    ]);
  });

  it("say when a picture is gone, and let it be tried again", async () => {
    start().on("POST /admin/papers/picture", () => new Refusal(404, { code: "papers.unknown_picture" }));
    const user = await openPerson();
    const shown = await card("Photo of your face");
    await user.click(shown.getByRole("button", { name: "Show the pictures: Photo of your face" }));

    expect(await shown.findByRole("alert")).toBeVisible();
    expect(shown.getByRole("button", { name: "Show the pictures: Photo of your face" })).toBeVisible();
  });

  it("are accepted with a corrected last day", async () => {
    const server = start().on("POST /admin/papers/accept", () => ({
      ...person,
      papers: [paper("face"), { ...licence, state: "Accepted" }],
    }));
    const user = await openPerson();
    await user.click(await screen.findByRole("button", { name: "Accept: Driving licence" }));
    const dialog = within(await screen.findByRole("dialog"));
    await user.clear(dialog.getByLabelText("Last day"));
    await user.type(dialog.getByLabelText("Last day"), "2031-05-05");
    await user.click(dialog.getByRole("button", { name: "Accept" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/papers/accept")[0]?.body).toEqual({
      accountId: "a1",
      id: "p-driving_licence",
      lastDay: "2031-05-05",
    });
    expect((await card("Driving licence")).getByText("Accepted")).toBeVisible();
    expect(screen.queryByRole("button", { name: "Accept: Driving licence" })).toBeNull();
  });

  it("are asked for again with a reason, and a conflict is explained", async () => {
    let isDecided = true;
    const server = start().on("POST /admin/papers/refuse", () =>
      isDecided
        ? new Refusal(409, { code: "papers.decided" })
        : {
            ...person,
            papers: [
              paper("face", { state: "Refused", refusal: { reason: "unclear", note: null } }),
              paper("driving_licence", {
                state: "Refused",
                refusal: { reason: "other", note: "Wrong year" },
              }),
            ],
          },
    );
    const user = await openPerson();
    await user.click(await screen.findByRole("button", { name: "Ask for a new one: Photo of your face" }));
    const dialog = within(await screen.findByRole("dialog"));
    await user.click(dialog.getByRole("button", { name: "Ask for a new one" }));
    expect(await dialog.findByText("Somebody decided this paper meanwhile.")).toBeVisible();

    isDecided = false;
    await user.selectOptions(dialog.getByLabelText("What is wrong"), "Something else");
    await user.type(dialog.getByLabelText("Words for the person"), "Wrong year");
    await user.click(dialog.getByRole("button", { name: "Ask for a new one" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/papers/refuse")[1]?.body).toEqual({
      accountId: "a1",
      id: "p-face",
      refusal: "other",
      note: "Wrong year",
    });
    expect((await card("Photo of your face")).getByText("Hard to read")).toBeVisible();
    expect((await card("Driving licence")).getByText("Wrong year")).toBeVisible();
  });

  it("mark a woman only as the National ID says", async () => {
    const server = start().on("POST /admin/papers/mark", () => ({ ...person, isWoman: true }));
    const user = await openPerson();
    await user.selectOptions(await screen.findByLabelText("Woman, on the National ID"), "Yes");

    await waitFor(() => expect(screen.getByLabelText("Woman, on the National ID")).toHaveValue("yes"));
    expect(server.sent("POST /admin/papers/mark")[0]?.body).toEqual({ accountId: "a1", isWoman: true });
  });
});

describe("a rider", () => {
  const withRider = (more: Partial<TeamRider>) => ({ ...person, rider: { ...rider, ...more } });

  it("is approved only when everything is ready", async () => {
    start();
    await openPerson();
    expect(await screen.findByText(/can be approved when every paper is accepted/)).toBeVisible();
    expect(screen.queryByRole("button", { name: "Approve this rider" })).toBeNull();
  });

  it("is approved", async () => {
    const server = start(withRider({ canBeApproved: true })).on("POST /admin/riders/approve", () =>
      withRider({ state: "Approved" }),
    );
    const user = await openPerson();
    await user.click(await screen.findByRole("button", { name: "Approve this rider" }));

    expect(await screen.findByText("Approved")).toBeVisible();
    expect(server.sent("POST /admin/riders/approve")[0]?.body).toEqual({ accountId: "a1" });
  });

  it.each([
    ["Waiting", "Refuse", "Refuse this rider", "refuse", "Refused"],
    ["Approved", "Stop", "Stop this rider", "stop", "Stopped"],
    ["Stopped", "Let", "Let the rider work again", "resume", "Approved"],
  ] as const)("that is %s can change with a reason", async (state, start_, action, path, after) => {
    const server = start(withRider({ state })).on(`POST /admin/riders/${path}`, () =>
      withRider({ state: after, reason: "Test" }),
    );
    const user = await openPerson();
    await user.click(await screen.findByRole("button", { name: new RegExp(`^${start_} .*Jamal Uddin`) }));
    const dialog = within(await screen.findByRole("dialog"));
    await user.type(dialog.getByLabelText("Reason"), "Test");
    await user.click(dialog.getByRole("button", { name: action }));

    expect(await screen.findByText("Reason: Test")).toBeVisible();
    expect(server.sent(`POST /admin/riders/${path}`)[0]?.body).toEqual({ accountId: "a1", reason: "Test" });
  });

  it("is only looked at by somebody who may not decide", async () => {
    start(withRider({ canBeApproved: true }), rights.slice(0, 1));
    await openPerson();
    expect(await screen.findByText("Waiting for the check")).toBeVisible();
    expect(screen.queryByRole("button", { name: "Approve this rider" })).toBeNull();
  });

  it("is not part of a customer's check", async () => {
    start({ ...person, name: "Salma Khatun", rider: null });
    await openPerson("Salma Khatun");
    expect(await screen.findByText(/A customer who sent a National ID/)).toBeVisible();
    expect(screen.queryByText("Vehicles")).toBeNull();
  });
});
