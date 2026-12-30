import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { MarkingChoices } from "@/features/marking/marking.ts";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { Fault, LiveModel, Model, PictureSet, Score } from "./models.ts";

const choice = (key: string, name: string) => ({ key, texts: { en: { name } } });

const names: MarkingChoices = {
  mostBoxes: 2,
  smallestSide: 0.01,
  dangers: [choice("pothole", "Pothole")],
  lookalikes: [choice("shadow", "Shadow")],
  lights: [choice("night", "Night")],
  weathers: [choice("rain", "Rain")],
  hindrances: [choice("glare", "Glare")],
};

const share = (value: number) => ({ right: 8, total: 10, value, lowest: value - 0.1, highest: value + 0.1 });
const score = (value: number, enough = true): Score => ({
  pictures: 1200,
  found: share(value),
  right: share(value),
  enough,
});

const model = (number: number, faults: Fault[] = [], changes: Partial<Model["facts"]> = {}): Model => ({
  number,
  broughtAt: "2027-01-01T00:00:00Z",
  faults,
  facts: {
    name: "D-FINE",
    licence: "Apache-2.0",
    seconds: 0.0421,
    set: { number: 4, missing: [] },
    scores: {
      total: share(0.7),
      all: score(0.8),
      types: [{ name: "pothole", ...score(0.6, false) }],
      conditions: [{ name: "weather.rain", ...score(0.5) }],
      mistaken: [{ name: "shadow", times: 7 }],
    },
    comparison: {
      reason: "higher_score",
      sure: false,
      others: [{ name: "RF-DETR", seconds: 0.05, total: null, found: null, right: null }],
    },
    ...changes,
  },
});

const none: LiveModel = { number: null, canReturn: false, before: null };

function start(models: Model[], live = none) {
  return new FakeServer(["models.manage"])
    .on("GET /admin/models", () => ({ items: models, hasMore: false }))
    .on("GET /admin/models/names", () => names)
    .on("GET /admin/models/live", () => live);
}

const card = (name: string) => screen.findByRole("region", { name });
type User = Awaited<ReturnType<typeof open>>;

async function giveReason(user: User, button: string) {
  const dialog = within(await screen.findByRole("dialog"));
  await user.type(dialog.getByLabelText("Reason"), "Better");
  await user.click(dialog.getByRole("button", { name: button }));
}

describe("the pothole models", () => {
  it("says that no model is live and that none was brought in", async () => {
    start([]);
    await open("/models");

    expect(await screen.findByText(/No model is live/)).toBeInTheDocument();
    expect(screen.getByText(/No model has been brought in yet/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Stop the model" })).not.toBeInTheDocument();
  });

  it("isn't shown to a person without the right", async () => {
    new FakeServer(["pictures.mark"]);
    await open("/models");

    expect(await screen.findByRole("link", { name: "Mark pictures" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Models" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Picture sets" })).not.toBeInTheDocument();
  });

  it("shows the scores of a model with how sure they are", async () => {
    start([model(3)], { number: 3, canReturn: false, before: null });
    const user = await open("/models");
    const shown = within(await card("Model 3"));

    expect(shown.getByText("Live now")).toBeInTheDocument();
    expect(shown.getByText("70% (likely 60% to 80%)")).toBeInTheDocument();
    expect(shown.getByText("42 ms")).toBeInTheDocument();
    expect(shown.queryByRole("button", { name: "Put model 3 live" })).not.toBeInTheDocument();

    await user.click(shown.getByRole("button", { name: "Show every score of model 3" }));
    const types = within(shown.getByRole("region", { name: "By type of danger" }));
    expect(await types.findByText("Pothole")).toBeInTheDocument();
    expect(types.getByText("Too few pictures to be sure")).toBeInTheDocument();
    expect(types.getByText("1,200")).toBeInTheDocument();
    expect(shown.getByText("Rain")).toBeInTheDocument();
    expect(shown.getByText("Shadow")).toBeInTheDocument();
    expect(shown.getByText(/It had the highest total score\. The difference is small/)).toBeInTheDocument();
    expect(shown.getAllByText("No score")).toHaveLength(3);

    await user.click(shown.getByRole("button", { name: "Hide the scores of model 3" }));
    expect(shown.queryByRole("table")).not.toBeInTheDocument();
  });

  it("names what the pictures lacked and leaves out a reason it doesn't know", async () => {
    start([
      model(1, [], {
        set: { number: 4, missing: ["pothole", "gone_type"] },
        comparison: { reason: "new_reason", sure: true, others: [] },
      }),
    ]);
    const user = await open("/models");
    await user.click(await screen.findByRole("button", { name: "Show every score of model 1" }));

    expect(
      await screen.findByText("Not in the pictures it learned from: Pothole and gone_type"),
    ).toBeInTheDocument();
    expect(screen.queryByText(/new_reason|difference is small/)).not.toBeInTheDocument();
  });

  it("puts a model live with the keyboard only", async () => {
    const server = start([model(2), model(1)], { number: 1, canReturn: false, before: null }).on(
      "POST /admin/models/live",
      () => ({ number: 2, canReturn: true, before: 1 }),
    );
    const user = await open("/models");
    (await screen.findByRole("button", { name: "Put model 2 live" })).focus();
    await user.keyboard("{Enter}");
    const dialog = within(await screen.findByRole("dialog"));
    dialog.getByLabelText("Reason").focus();
    await user.keyboard("Better");
    await user.tab();
    await user.keyboard("{Enter}");

    await waitFor(() =>
      expect(server.sent("POST /admin/models/live")[0]?.body).toEqual({
        number: 2,
        instead: 1,
        reason: "Better",
      }),
    );
    await waitFor(() => expect(server.sent("GET /admin/models/live").length).toBeGreaterThan(1));
  });

  it("says why a worse model can't go live", async () => {
    start(
      [
        model(2, [
          { code: "models.misses_more", condition: null },
          { code: "models.worse_condition", condition: "weather.rain" },
        ]),
      ],
      { number: 1, canReturn: false, before: null },
    );
    await open("/models");
    const shown = within(await card("Model 2"));

    expect(shown.getByText("This model can't go live")).toBeInTheDocument();
    expect(shown.getByText("This model misses more holes than the live one.")).toBeInTheDocument();
    expect(await shown.findByText(/fewer holes in this condition: Rain/)).toBeInTheDocument();
    expect(shown.queryByRole("button", { name: "Put model 2 live" })).not.toBeInTheDocument();
  });

  it.each([
    { button: "Go back to model 1", action: "Go back", path: "return" },
    { button: "Stop the model", action: "Stop the model", path: "stop" },
  ])("sends which model was seen with $path", async ({ button, action, path }) => {
    const server = start([model(2)], { number: 2, canReturn: true, before: 1 }).on(
      `POST /admin/models/${path}`,
      () => new Refusal(409, { code: "models.changed_meanwhile" }),
    );
    const user = await open("/models");
    await user.click(await screen.findByRole("button", { name: button }));
    await giveReason(user, action);

    expect(await screen.findByText(/Somebody else has just changed the live model/)).toBeInTheDocument();
    expect(server.sent(`POST /admin/models/${path}`)[0]?.body).toEqual({ instead: 2, reason: "Better" });
  });

  it("brings in a package, and asks for the file when it is missing", async () => {
    const server = start([]).on("POST /admin/models", () => model(1));
    const user = await open("/models");
    await user.click(await screen.findByRole("button", { name: "Bring in a model" }));
    await giveReason(user, "Bring in a model");
    expect(await screen.findByLabelText("Model package")).toHaveAccessibleDescription(
      /isn't a model package/,
    );
    expect(server.sent("POST /admin/models")).toHaveLength(0);

    const file = new File(["zip"], "model.zip", { type: "application/zip" });
    vi.spyOn(FormData.prototype, "get").mockImplementation((name) => (name === "package" ? file : null));
    await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Bring in a model" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(server.sent("POST /admin/models")[0]?.query.get("reason")).toBe("Better");
  });
});

describe("the sets of pictures", () => {
  const counts = (learning: number, tuning: number, hidden: number) => ({
    name: "",
    learning,
    tuning,
    hidden,
  });
  const set = (changes: Partial<PictureSet> = {}): PictureSet => ({
    number: 4,
    madeAt: "2027-01-01T00:00:00Z",
    left: 1003,
    counts: { pictures: counts(1000, 3, 2), empty: counts(10, 1, 0) },
    rare: ["pothole"],
    ...changes,
  });
  const startSets = (sets: PictureSet[]) =>
    start([]).on("GET /admin/training/sets", () => ({ items: sets, hasMore: false }));

  beforeEach(() => {
    vi.stubGlobal(
      "URL",
      Object.assign(URL, { createObjectURL: vi.fn(() => "blob:set"), revokeObjectURL: vi.fn() }),
    );
  });

  it("makes the first set", async () => {
    const server = startSets([]).on("POST /admin/training/sets", () => set());
    const user = await open("/sets");
    expect(await screen.findByText(/No set has been made yet/)).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Make a set" }));
    await giveReason(user, "Make a set");

    await waitFor(() =>
      expect(server.sent("POST /admin/training/sets")[0]?.body).toEqual({ reason: "Better" }),
    );
  });

  it("shows how the pictures are shared out, what is rare and what was deleted", async () => {
    startSets([set(), set({ number: 3, left: 1005, rare: [] })]);
    await open("/sets");
    const latest = within(await card("Set 4"));

    expect(latest.getByText("1,000")).toBeInTheDocument();
    expect(latest.getByText("10 without a danger")).toBeInTheDocument();
    expect(latest.getByText("2 of these pictures were deleted later.")).toBeInTheDocument();
    expect(await latest.findByText("Too few pictures of: Pothole")).toBeInTheDocument();
    const older = within(await card("Set 3"));
    expect(older.queryByText(/deleted later|Too few/)).not.toBeInTheDocument();
  });

  it("downloads a set under its own name", async () => {
    const saved: string[] = [];
    vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download);
    });
    const server = startSets([set()]).on("POST /admin/training/sets/download", () => new Response("zip"));
    const user = await open("/sets");
    await user.click(await screen.findByRole("button", { name: "Download set 4" }));
    await giveReason(user, "Download");

    await waitFor(() => expect(saved).toEqual(["set-4.zip"]));
    expect(server.sent("POST /admin/training/sets/download")[0]?.body).toEqual({
      number: 4,
      reason: "Better",
    });
  });
});
