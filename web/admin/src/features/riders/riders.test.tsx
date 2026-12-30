import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { Report, ReportFile } from "@/features/reviews/reviews.ts";
import { dangerType, startWithDangers } from "@/testing/dangers.ts";
import { open, Refusal } from "@/testing/server.tsx";
import type { DoubtedHole, Rider, RiderReport, Step, StepList, StepReview, SuddenPlace } from "./riders.ts";

const id = "00000000-0000-7000-8000-0000aaaa1111";
const place = { latitude: 23.81, longitude: 90.41 };

const rider = (more: Partial<Rider> = {}): Rider => ({
  accountId: id,
  trusted: false,
  trust: 40,
  approved: 2,
  rejected: 3,
  signs: ["TooFast"],
  lockedFiles: 1,
  step: null,
  ...more,
});

const step = (more: Partial<Step> = {}): Step => ({
  id: "step",
  accountId: id,
  kind: "Warning",
  scope: "Everything",
  reason: "False holes",
  givenBy: "someone",
  givenAt: "2027-01-01T00:00:00Z",
  endsAt: null,
  liftedAt: null,
  liftReason: null,
  question: null,
  askedAt: null,
  reply: null,
  repliedAt: null,
  inForce: true,
  ...more,
});

const file = (more: Partial<ReportFile> = {}): ReportFile => ({
  id: "picture",
  kind: "Picture",
  state: "Checked",
  refusal: null,
  hidden: false,
  ...more,
});

const report = (more: Partial<RiderReport> = {}): RiderReport => ({
  id: "report",
  type: "pothole",
  place,
  accuracyMetres: 5,
  answer: null,
  direction: 90,
  height: "Ground",
  note: "Deep",
  seenAt: "2027-01-01T00:00:00Z",
  sentAt: "2027-01-01T00:00:00Z",
  files: [],
  find: null,
  state: "Waiting",
  ...more,
});

function start(rights = ["riders.manage", "reports.review"]) {
  return startWithDangers([], rights)
    .on("GET /danger-types", () => [dangerType("pothole").type])
    .on("GET /admin/riders", () => ({ items: [rider()], hasMore: false }))
    .on(`GET /admin/riders/${id}`, () => rider())
    .on(`GET /admin/riders/${id}/steps`, (): StepList => ({ steps: [], next: "Warning" }))
    .on(`GET /admin/riders/${id}/reports`, () => ({ items: [], hasMore: false }))
    .on("GET /admin/riders/step-reviews", () => [])
    .on("GET /admin/viewers/stopped", () => []);
}

const openRider = () => open(`/riders?rider=${id}`);
type User = Awaited<ReturnType<typeof open>>;

async function answer(user: User, button: string, reason = "Looked at it") {
  await user.click(await screen.findByRole("button", { name: button }));
  const dialog = within(screen.getByRole("dialog"));
  await user.type(dialog.getByLabelText("Reason"), reason);
  return dialog;
}

beforeEach(() => {
  vi.stubGlobal(
    "URL",
    Object.assign(URL, { createObjectURL: vi.fn(() => "blob:shown"), revokeObjectURL: vi.fn() }),
  );
});

describe("riders and misuse", () => {
  it("lists riders page by page and leads to one of them", async () => {
    const other = "00000000-0000-7000-8000-0000bbbb2222";
    const server = start().on("GET /admin/riders", ({ query }) =>
      query.get("before")
        ? { items: [rider({ accountId: other, trusted: true, signs: [], step: "Block" })], hasMore: false }
        : { items: [rider()], hasMore: true },
    );
    const user = await open("/riders");
    const list = within(await screen.findByRole("region", { name: "Riders to look at" }));
    expect(list.getAllByRole("row")[1]).toHaveTextContent(/aaaa1111.*40.*No.*Nobody can ride so fast.*1/);

    await user.click(screen.getByRole("button", { name: "Show more" }));
    await waitFor(() => expect(list.getAllByRole("row")).toHaveLength(3));
    expect(list.getAllByRole("row")[2]).toHaveTextContent(/bbbb2222.*Yes.*Block/);
    expect(server.sent("GET /admin/riders")[1]?.query.get("before")).toBe(id);

    await user.click(screen.getByRole("link", { name: "Rider aaaa1111" }));
    expect(await screen.findByRole("heading", { level: 1, name: "Rider aaaa1111" })).toHaveFocus();
    expect(await screen.findByText("Approved: 2. Rejected: 3.")).toBeVisible();
    expect(await screen.findByText("There are no steps against this rider.")).toBeVisible();
    expect(await screen.findByText("This rider has sent no report.")).toBeVisible();
  });

  it("is closed without the right", async () => {
    const server = start(["reports.review"]);
    await open("/riders");

    expect(await screen.findByRole("heading", { name: "You can't open this page" })).toBeVisible();
    expect(screen.queryByRole("link", { name: "Riders and misuse" })).toBeNull();
    expect(server.sent("GET /admin/riders")).toHaveLength(0);
  });

  it("gives and takes trust with a reason", async () => {
    let trusted = false;
    const server = start()
      .on(`GET /admin/riders/${id}`, () => rider({ trusted }))
      .on("POST /admin/riders/trust", ({ body }) => {
        trusted = (body as { trusted: boolean }).trusted;
        return body;
      });
    const user = await openRider();
    let dialog = await answer(user, "Make trusted");
    await user.click(dialog.getByRole("button", { name: "Make trusted" }));

    dialog = await answer(user, "Take the trust away");
    await user.click(dialog.getByRole("button", { name: "Take the trust away" }));
    expect(await screen.findByRole("button", { name: "Make trusted" })).toBeVisible();
    expect(server.sent("POST /admin/riders/trust").map(({ body }) => body)).toEqual([
      { accountId: id, trusted: true, reason: "Looked at it" },
      { accountId: id, trusted: false, reason: "Looked at it" },
    ]);
  });

  it("takes a step with its length and what it stops", async () => {
    const server = start().on("POST /admin/riders/steps", () => step());
    const user = await openRider();
    const dialog = await answer(user, "Take a step", "Sixty blurry pictures");
    expect(dialog.getByLabelText("Step")).toHaveValue("Warning");
    expect(dialog.queryByLabelText("Hours")).toBeNull();

    await user.selectOptions(dialog.getByLabelText("Step"), "Upload limit");
    expect(dialog.queryByLabelText("What stops")).toBeNull();
    await user.selectOptions(dialog.getByLabelText("Step"), "Suspension");
    await user.selectOptions(dialog.getByLabelText("What stops"), "Only pictures and videos");
    await user.type(dialog.getByLabelText("Hours"), "72");
    await user.click(dialog.getByRole("checkbox", { name: "Very serious misuse" }));
    await user.click(dialog.getByRole("button", { name: "Take a step" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/riders/steps")[0]?.body).toEqual({
      accountId: id,
      kind: "Suspension",
      scope: "Uploads",
      hours: 72,
      verySerious: true,
      reason: "Sixty blurry pictures",
    });
  });

  it("shows what a colleague did a moment earlier", async () => {
    let steps: StepList = { steps: [], next: "Block" };
    const server = start()
      .on(`GET /admin/riders/${id}/steps`, () => steps)
      .on("POST /admin/riders/steps", () => {
        steps = { steps: [step({ kind: "Block", reason: "By a colleague" })], next: "Block" };
        return new Refusal(409, { code: "misuse.already_blocked", field: "accountId" });
      });
    const user = await openRider();
    const dialog = await answer(user, "Take a step");
    await user.click(dialog.getByRole("button", { name: "Take a step" }));

    expect(await screen.findByText("By a colleague")).toBeInTheDocument();
    expect(server.sent("POST /admin/riders/steps")[0]?.body).toMatchObject({
      kind: "Block",
      scope: "Everything",
      hours: null,
      verySerious: false,
    });
  });

  it("keeps the refusal of a step beside what was written", async () => {
    start().on(
      "POST /admin/riders/steps",
      () => new Refusal(409, { code: "misuse.too_soon", field: "kind" }),
    );
    const user = await openRider();
    const dialog = await answer(user, "Take a step");
    await user.click(dialog.getByRole("button", { name: "Take a step" }));

    expect(await dialog.findByText(/An earlier step comes first/)).toBeVisible();
    expect(dialog.getByLabelText("Reason")).toHaveValue("Looked at it");
  });

  it("shows a long history and lifts only a step in force", async () => {
    const old = Array.from({ length: 40 }, (_, index) =>
      step({ id: `old-${index}`, inForce: false, endsAt: "2027-01-02T00:00:00Z" }),
    );
    const server = start()
      .on(`GET /admin/riders/${id}/steps`, () => ({
        steps: [
          step({ id: "now", kind: "Suspension", scope: "Uploads", endsAt: "2027-02-01T00:00:00Z" }),
          step({ id: "lifted", inForce: false, liftedAt: "2027-01-01T00:00:00Z", liftReason: "A mistake" }),
          ...old,
        ],
        next: null,
      }))
      .on("POST /admin/riders/steps/lift", () => step());
    const user = await openRider();
    const table = within(await screen.findByRole("region", { name: "Steps against misuse" }));
    const rows = table.getAllByRole("row");
    expect(rows).toHaveLength(43);
    expect(rows[1]).toHaveTextContent(/Suspension \(Only pictures and videos\).*In force.*1 February/);
    expect(rows[2]).toHaveTextContent(/Lifted.*A mistake/);
    expect(rows[3]).toHaveTextContent(/Over/);
    expect(screen.queryByRole("button", { name: "Take a step" })).toBeNull();

    const dialog = await answer(user, "Lift: Suspension");
    await user.click(dialog.getByRole("button", { name: "Lift" }));
    await waitFor(() =>
      expect(server.sent("POST /admin/riders/steps/lift")[0]?.body).toEqual({
        id: "now",
        reason: "Looked at it",
      }),
    );
  });

  it("opens the files of a report only when asked, and shows a hidden one again", async () => {
    const server = start()
      .on(`GET /admin/riders/${id}/reports`, () => ({
        items: [report({ files: [file({ hidden: true })] }), report({ id: "bare", state: "Rejected" })],
        hasMore: false,
      }))
      .on("GET /admin/uploads/picture/file", () => new Response("picture"))
      .on("POST /admin/uploads/hide", () => undefined);
    const user = await openRider();
    const rows = within(await screen.findByRole("region", { name: "Reports" })).getAllByRole("row");
    expect(rows[2]).toHaveTextContent(/Rejected.*0/);
    await user.click(screen.getByRole("button", { name: "Open the files (1)" }));
    expect(server.sent("GET /admin/uploads/picture/file")).toHaveLength(0);

    const dialog = await answer(user, "Show Picture 1 again");
    await user.click(dialog.getByRole("button", { name: "Show again" }));

    expect(await screen.findByRole("img", { name: "Picture 1" })).toBeVisible();
    expect(server.sent("POST /admin/uploads/hide")[0]?.body).toMatchObject({ id: "picture", hidden: false });
  });

  it("shows only the number of files to someone who can't check reports", async () => {
    start(["riders.manage"]).on(`GET /admin/riders/${id}/reports`, () => ({
      items: [report({ files: [file()] })],
      hasMore: false,
    }));
    await openRider();

    const reports = await screen.findByRole("region", { name: "Reports" });
    expect(within(reports).getAllByRole("row")[1]).toHaveTextContent(/Waiting.*Deep.*1/);
    expect(screen.queryByRole("button", { name: /Open the files/ })).toBeNull();
  });

  it("says when the rider is unknown", async () => {
    start().on(`GET /admin/riders/${id}`, () => new Refusal(404, { code: "senders.unknown" }));
    await openRider();

    expect(await screen.findByText("This person has no account.")).toBeVisible();
  });
});

describe("requests of riders and stopped team members", () => {
  const asked = (more: Partial<Step>, mayDecide = true): StepReview => ({
    step: step({ question: "It was not me", askedAt: "2027-01-03T00:00:00Z", ...more }),
    mayDecide,
  });

  it("answers a review, but not one of your own steps", async () => {
    let waiting = [asked({ kind: "Block" }), asked({ id: "own" }, false)];
    const server = start()
      .on("GET /admin/riders/step-reviews", () => waiting)
      .on("POST /admin/riders/step-reviews/decide", ({ body }) => {
        waiting = waiting.slice(1);
        return body;
      });
    const user = await open("/riders");
    const list = within(await screen.findByRole("region", { name: "Riders who ask for a review" }));
    expect(list.getAllByRole("row")[2]).toHaveTextContent(/Another team member must decide this/);
    expect(screen.getByRole("button", { name: "Lift the step of rider aaaa1111" })).toBeVisible();

    const dialog = await answer(user, "Keep the step of rider aaaa1111");
    await user.click(dialog.getByRole("button", { name: "Keep" }));

    await waitFor(() => expect(list.getAllByRole("row")).toHaveLength(2));
    expect(server.sent("POST /admin/riders/step-reviews/decide")[0]?.body).toEqual({
      id: "step",
      lift: false,
      reason: "Looked at it",
    });
  });

  it("lets a colleague open pictures again, but not yourself", async () => {
    const stopped = { stoppedAt: "2027-01-01T00:00:00Z", endsAt: "2027-01-02T00:00:00Z" };
    let viewers = [
      { ...stopped, accountId: "cccc3333", mayDecide: true },
      { ...stopped, accountId: "dddd4444", mayDecide: false },
    ];
    const server = start()
      .on("GET /admin/viewers/stopped", () => viewers)
      .on("POST /admin/viewers/resume", () => {
        viewers = [];
      });
    const user = await open("/riders");
    const name = "Team members who can't open pictures now";
    const list = within(await screen.findByRole("region", { name }));
    expect(list.getAllByRole("row")[2]).toHaveTextContent(/dddd4444.*your own account/);

    const dialog = await answer(user, "Let cccc3333 open pictures again");
    await user.click(dialog.getByRole("button", { name: "Let them open pictures" }));

    await waitFor(() => expect(screen.queryByRole("region", { name })).toBeNull());
    expect(server.sent("POST /admin/viewers/resume")[0]?.body).toEqual({
      accountId: "cccc3333",
      reason: "Looked at it",
    });
  });
});

describe("dangers from blocked riders", () => {
  const hole = (more: Partial<DoubtedHole> = {}): DoubtedHole => ({
    id: "hole",
    number: 2,
    type: "pothole",
    place,
    riders: 3,
    otherRiders: 1,
    doubtedAt: "2027-01-01T00:00:00Z",
    mayDecide: true,
    ...more,
  });
  const name = "Pothole at 23.81000, 90.41000";

  it.each([
    ["Keep", `Keep ${name}`, "POST /admin/reviews/doubted/keep", { id: "hole" }],
    ["Take back", `Take back ${name}`, "POST /admin/reviews/undo", { id: "hole", number: 2 }],
  ])("%s decides about one", async (action, button, route, sent) => {
    let holes = [hole()];
    const server = start(["reports.review", "dangers.view"])
      .on("GET /admin/reviews/doubted", () => ({ items: holes, hasMore: false }))
      .on(route, () => {
        holes = [];
      });
    const user = await open("/doubted");
    expect(await screen.findByRole("link", { name })).toHaveAttribute("href", "/map?danger=hole");
    const dialog = await answer(user, button);
    await user.click(dialog.getByRole("button", { name: action }));

    expect(await screen.findByText("Nothing is waiting for you.")).toBeVisible();
    expect(server.sent(route)[0]?.body).toEqual({ ...sent, reason: "Looked at it" });
  });

  it("shows no link without the map, and no decision about your own report", async () => {
    start(["reports.review"]).on("GET /admin/reviews/doubted", () => ({
      items: [hole({ mayDecide: false })],
      hasMore: false,
    }));
    await open("/doubted");

    expect(await screen.findByText(/You reported this danger yourself/)).toBeVisible();
    expect(screen.getByText(name)).toBeVisible();
    expect(screen.queryByRole("link", { name })).toBeNull();
    expect(screen.queryByRole("button", { name: /^Keep/ })).toBeNull();
  });
});

describe("places with hard braking", () => {
  const sudden = (more: Partial<SuddenPlace> = {}): SuddenPlace => ({
    id: "sudden",
    place,
    direction: 90,
    riders: 3,
    brakes: 6,
    swerves: 1,
    lastHour: "2027-01-01T00:00:00Z",
    ...more,
  });

  it("shows each place and closes one with a reason", async () => {
    let places = [
      sudden(),
      sudden({ id: "other", place: { latitude: 23.9, longitude: 90.4 }, direction: null }),
    ];
    const server = start(["reports.review"])
      .on("GET /admin/sudden-places", () => ({ items: places, hasMore: false }))
      .on("POST /admin/sudden-places/close", () => {
        places = [];
      });
    const user = await open("/sudden-places");
    const row = within(await screen.findByRole("row", { name: /23\.81000, 90\.41000/ }));
    expect(row.getByText("6")).toBeVisible();
    const dialog = await answer(user, "Close the place 23.81000, 90.41000");
    await user.click(dialog.getByRole("button", { name: "Close" }));

    expect(await screen.findByText("Nothing is waiting for you.")).toBeVisible();
    expect(server.sent("POST /admin/sudden-places/close")[0]?.body).toEqual({
      id: "sudden",
      reason: "Looked at it",
    });
  });
});

describe("from a report to its riders", () => {
  const { state: _, ...waiting } = report();
  const turn = {
    item: {
      report: waiting satisfies Report,
      joined: [],
      support: { riders: 1, trips: 1 },
      signs: [],
      heldUntil: "2027-01-01T01:00:00Z",
      surePercent: 90,
    },
    waiting: 1,
  };

  async function take() {
    const user = await open("/reviews");
    await user.click(await screen.findByRole("button", { name: "Take the next report" }));
    await screen.findByRole("button", { name: "Reject" });
    return user;
  }

  it("leads there with the right to manage riders", async () => {
    start()
      .on("POST /admin/reviews/take", () => turn)
      .on("GET /admin/reports/report/riders", () => [rider()]);
    const user = await take();
    await user.click(screen.getByRole("button", { name: "Show who reported it" }));

    expect(await screen.findByRole("link", { name: "Rider aaaa1111" })).toHaveAttribute(
      "href",
      `/riders?rider=${id}`,
    );
  });

  it("offers nothing to a reviewer without it", async () => {
    start(["reports.review"]).on("POST /admin/reviews/take", () => turn);
    await take();

    expect(screen.queryByRole("button", { name: "Show who reported it" })).toBeNull();
  });
});
