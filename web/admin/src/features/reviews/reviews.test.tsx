import { screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { dangerType, startWithDangers } from "@/testing/dangers.ts";
import { open, Refusal } from "@/testing/server.tsx";
import { keepEvery, type Report, type ReportFile } from "./reviews.ts";

const file = (id: string, more: Partial<ReportFile> = {}): ReportFile => ({
  id,
  kind: "Picture",
  state: "Checked",
  refusal: null,
  hidden: false,
  ...more,
});

const report = (id: string, more: Partial<Report> = {}): Report => ({
  id,
  type: "pothole",
  place: { latitude: 23.81, longitude: 90.41 },
  accuracyMetres: 6.4,
  direction: 90,
  height: "Ground",
  note: "Deep, after the bridge",
  seenAt: "2027-01-01T00:00:00Z",
  sentAt: "2027-01-01T00:05:00Z",
  files: [],
  find: null,
  answer: null,
  ...more,
});

const turn = (item?: Report, joined: Report[] = []) => ({
  item: item
    ? {
        report: item,
        joined,
        support: { riders: joined.length + 1, trips: 5 },
        signs: joined.length > 0 ? ["TooFast", "NewRider"] : [],
        heldUntil: "2027-01-01T01:00:00Z",
        surePercent: 90,
      }
    : null,
  waiting: item ? 1 : 0,
});

const seen = { model: 3, certainty: 0.7, chance: 0.9, widthMetres: 0.624, alone: true };

const takenAway = new Refusal(409, { code: "reviews.not_held" });

function start(reports: Report[]) {
  const waiting = [...reports];
  return startWithDangers([], ["reports.review"])
    .on("GET /danger-types", () => ["pothole", "road_block"].map((key) => dangerType(key).type))
    .on("POST /admin/reviews/take", () => turn(waiting.shift()))
    .on("POST /admin/reviews/give-back", () => undefined)
    .on("POST /admin/reviews/decide", ({ body }) => ({ number: 1, kind: (body as { kind: string }).kind }))
    .on("GET /admin/uploads/picture/file", () => new Response("picture"))
    .on("GET /admin/uploads/video/file", () => new Response("video"));
}

async function take() {
  const user = await open("/reviews");
  await user.click(await screen.findByRole("button", { name: "Take the next report" }));
  return user;
}

beforeEach(() => {
  vi.stubGlobal(
    "URL",
    Object.assign(URL, { createObjectURL: vi.fn(() => "blob:shown"), revokeObjectURL: vi.fn() }),
  );
});

afterEach(() => vi.useRealTimers());

describe("the check of reports", () => {
  it("approves a report with the keyboard alone and shows the next one", async () => {
    const server = start([report("a"), report("b", { type: "road_block" })]);
    const user = await open("/reviews");
    const next = await screen.findByRole("button", { name: "Take the next report" });

    while (document.activeElement !== next) {
      await user.tab();
    }

    await user.keyboard("{Enter}");
    expect(await screen.findByRole("heading", { name: /^Pothole at/ })).toHaveFocus();
    expect(screen.getByText("Deep, after the bridge")).toBeVisible();
    expect(screen.getByText("6 metres")).toBeVisible();
    const depth = screen.getByLabelText("Depth in centimetres");
    const approve = screen.getByRole("button", { name: "Approve and warn riders" });

    while (document.activeElement !== depth) {
      await user.tab();
    }

    await user.keyboard("9");

    while (document.activeElement !== approve) {
      await user.tab();
    }

    await user.keyboard("{Enter}");

    expect(await screen.findByText(/^Approved: Pothole/)).toBeVisible();
    expect(await screen.findByRole("heading", { name: /^Temporary road block/ })).toHaveFocus();
    expect(server.sent("POST /admin/reviews/decide")[0]?.body).toMatchObject({
      id: "a",
      kind: "Approve",
      reason: null,
      hole: {
        type: "pothole",
        place: { latitude: 23.81, longitude: 90.41 },
        direction: 90,
        height: "Ground",
        size: { depthCm: 9, widthCm: null },
      },
    });
  });

  it.each([
    ["Yes", "It is a danger"],
    ["No", "It is not a danger"],
    ["NotSure", "Not sure"],
  ] as const)("shows what the person who filmed says: %s", async (answer, text) => {
    start([report("a", { find: seen, answer })]);
    await take();

    expect(await screen.findByText("The person who filmed says")).toBeVisible();
    expect(screen.getByText(text)).toBeVisible();
  });

  it.each([
    [0.9, "A danger: 90 of 100 finds like this are right (model 3)"],
    [0.89, "Possibly a danger: only 89 of 100 finds like this are right (model 3)"],
  ])("says how sure the model is with a chance of %s", async (chance, answer) => {
    start([report("a", { find: { ...seen, chance } })]);
    await take();

    expect(await screen.findByText(answer)).toBeVisible();
    expect(screen.getByText("About 62 cm. The depth is not known")).toBeVisible();
    expect(screen.getByText("Only the model. No rider has reported it and no bump was felt")).toBeVisible();
    expect(screen.getByLabelText("Depth in centimetres")).toHaveValue(null);
  });

  it("does not say that only the model saw a hole that was also felt", async () => {
    start([report("a", { find: { ...seen, alone: false } }), report("b")]);
    const user = await take();
    expect(await screen.findByText("What the model says")).toBeVisible();
    expect(screen.queryByText(/^Only the model/)).toBeNull();

    await user.click(screen.getByRole("button", { name: "Approve and warn riders" }));
    await screen.findByText(/^Approved: Pothole/);
    expect(screen.queryByText("What the model says")).toBeNull();
  });

  it("shows the other reports of the same hole with their files", async () => {
    const others = [
      report("b", { note: "I nearly fell", files: [file("picture")] }),
      report("c", { note: null }),
    ];
    start([]).on("POST /admin/reviews/take", () => turn(report("a"), others));
    await take();

    const joined = within(await screen.findByRole("region", { name: "2 more reports of the same danger" }));
    expect(joined.getByText("I nearly fell")).toBeVisible();
    expect(screen.getByText("Riders: 3. Separate trips: 5.")).toBeVisible();
    expect(screen.getByText("Nobody can ride so fast between two reports")).toBeVisible();
    expect(screen.getByText("New rider")).toBeVisible();
    expect(joined.getByRole("list", { name: "Pictures and videos" })).toBeVisible();
    expect(joined.getByText("This report has no picture or video.")).toBeVisible();
  });

  it.each([
    ["Reject", "Reject", /^Rejected: Pothole/],
    ["I can't tell", "CantTell", /^Not clear: Pothole/],
  ])("needs a reason to answer: %s", async (button, kind, answer) => {
    const server = start([report("a")]);
    const user = await take();
    await user.click(await screen.findByRole("button", { name: button }));
    await user.type(screen.getByLabelText("Reason"), "Only a shadow");
    await user.click(screen.getByRole("button", { name: button }));

    expect(await screen.findByText(answer)).toBeVisible();
    expect(server.sent("POST /admin/reviews/decide")[0]?.body).toEqual({
      id: "a",
      kind,
      hole: null,
      reason: "Only a shadow",
    });
    expect(await screen.findByRole("heading", { name: /No report is waiting/ })).toHaveFocus();
  });

  it("keeps the report when the answer has a mistake", async () => {
    start([report("a")]).on(
      "POST /admin/reviews/decide",
      () => new Refusal(400, { code: "request.required", field: "hole.direction" }),
    );
    const user = await take();
    await user.click(await screen.findByRole("button", { name: "Approve and warn riders" }));

    expect(await screen.findByText("Fill in this field.")).toBeVisible();
    expect(screen.getByLabelText("Direction of travel")).toBeInvalid();
    expect(screen.getByRole("heading", { name: /^Pothole at/ })).toBeVisible();
  });

  it("says when no report is waiting", async () => {
    start([]);
    await take();

    expect(await screen.findByRole("heading", { name: /No report is waiting/ })).toHaveFocus();
  });

  it("says when the queue can't be reached", async () => {
    start([]).on("POST /admin/reviews/take", () => new Refusal(503, { code: "request.service_off" }));
    await take();

    expect(await screen.findByRole("alert")).toBeVisible();
    expect(screen.getByRole("button", { name: "Take the next report" })).toBeEnabled();
  });

  it("goes on when someone else took the report meanwhile", async () => {
    start([report("a"), report("b", { type: "road_block" })]).on(
      "POST /admin/reviews/decide",
      () => takenAway,
    );
    const user = await take();
    await user.click(await screen.findByRole("button", { name: "Approve and warn riders" }));

    expect(await screen.findByText(/no longer kept for you/)).toBeVisible();
    expect(screen.queryByRole("heading", { name: /^Pothole at/ })).toBeNull();
    await user.click(screen.getByRole("button", { name: "Take the next report" }));
    expect(await screen.findByRole("heading", { name: /^Temporary road block/ })).toBeVisible();
    expect(screen.queryByText(/no longer kept for you/)).toBeNull();
  });

  it("keeps the report while the person looks, and stops when it is taken away", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const server = start([report("a")]).on("POST /admin/reviews/keep", () => undefined);
    await take();
    await screen.findByRole("heading", { name: /^Pothole at/ });

    await vi.advanceTimersByTimeAsync(keepEvery);
    await waitFor(() => expect(server.sent("POST /admin/reviews/keep")).toHaveLength(1));
    server.on("POST /admin/reviews/keep", () => new Refusal(503, { code: "request.service_off" }));
    await vi.advanceTimersByTimeAsync(keepEvery);
    expect(screen.getByRole("heading", { name: /^Pothole at/ })).toBeVisible();
    server.on("POST /admin/reviews/keep", () => takenAway);
    await vi.advanceTimersByTimeAsync(keepEvery);

    expect(await screen.findByText(/no longer kept for you/)).toBeVisible();
    expect(screen.queryByRole("heading", { name: /^Pothole at/ })).toBeNull();
  });

  it("gives the report back when asked and when the page is left", async () => {
    const server = start([report("a"), report("b")]);
    const user = await take();
    await user.click(await screen.findByRole("button", { name: "Give it back" }));
    await user.click(await screen.findByRole("button", { name: "Take the next report" }));
    await screen.findByRole("heading", { name: /^Pothole at/ });
    await user.click(screen.getByRole("link", { name: "Home" }));

    await waitFor(() =>
      expect(server.sent("POST /admin/reviews/give-back").map(({ body }) => body)).toEqual([
        { id: "a" },
        { id: "b" },
      ]),
    );
  });

  it("undoes the last decision and takes the report again", async () => {
    const server = start([report("a"), report("b"), report("a")]).on(
      "POST /admin/reviews/undo",
      () => undefined,
    );
    const user = await take();
    await user.click(await screen.findByRole("button", { name: "Approve and warn riders" }));
    await user.click(await screen.findByRole("button", { name: "Undo this decision" }));
    const dialog = within(screen.getByRole("dialog"));
    await user.type(dialog.getByLabelText("Reason"), "Wrong button");
    await user.click(dialog.getByRole("button", { name: "Undo" }));

    await waitFor(() => expect(server.sent("POST /admin/reviews/take")).toHaveLength(3));
    expect(server.sent("POST /admin/reviews/undo")[0]?.body).toEqual({
      id: "a",
      number: 1,
      reason: "Wrong button",
    });
    expect(screen.queryByText(/^Approved:/)).toBeNull();
  });
});

describe("the files of a report", () => {
  it("shows pictures and videos, fetched with the person's own right", async () => {
    const files = [file("picture"), file("video", { kind: "Video" })];
    const server = start([report("a", { files, accuracyMetres: null, direction: null, note: null })]);
    await take();

    expect(await screen.findByRole("img", { name: "Picture 1" })).toHaveAttribute("src", "blob:shown");
    expect(await screen.findByLabelText("Video 2")).toHaveAttribute("src", "blob:shown");
    expect(server.sent("GET /admin/uploads/picture/file")[0]?.signedAs).toMatch(/^Bearer/);
    expect(screen.getByText("Chosen on the map")).toBeVisible();
  });

  it("explains each file that can't be shown", async () => {
    const files = [
      file("a", { hidden: true }),
      file("b", { state: "Received" }),
      file("c", { state: "Deleted", refusal: "uploads.locked" }),
      file("d", { state: null, kind: null }),
    ];
    const server = start([report("a", { files })]);
    await take();
    const list = await screen.findByRole("list", { name: "Pictures and videos" });

    expect(within(list).getAllByRole("listitem")).toHaveLength(4);
    expect(within(list).getByText("This file didn't arrive, or it was deleted.")).toBeVisible();
    expect(server.calls.filter(({ path }) => path.endsWith("/file"))).toHaveLength(0);
  });

  it("hides a picture for a reason", async () => {
    const server = start([report("a", { files: [file("picture")] })]).on(
      "POST /admin/uploads/hide",
      () => undefined,
    );
    const user = await take();
    await user.click(await screen.findByRole("button", { name: "Hide Picture 1" }));
    const dialog = within(screen.getByRole("dialog"));
    await user.type(dialog.getByLabelText("Reason"), "Shows a face");
    await user.click(dialog.getByRole("button", { name: "Hide" }));

    await waitFor(() => expect(screen.queryByRole("img", { name: "Picture 1" })).toBeNull());
    expect(server.sent("POST /admin/uploads/hide")[0]?.body).toEqual({
      id: "picture",
      hidden: true,
      reason: "Shows a face",
    });
    expect(URL.revokeObjectURL).toHaveBeenCalledWith("blob:shown");
  });
});
