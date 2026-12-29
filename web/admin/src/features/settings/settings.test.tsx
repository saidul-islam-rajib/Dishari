import { act, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { Setting, SettingRules } from "./settings.ts";

const create = (
  key: string,
  rules: Partial<SettingRules>,
  value: string,
  more: Partial<Setting> = {},
): Setting => ({
  key,
  service: "accounts",
  rules: { kind: "Text", minimum: null, maximum: null, maximumLength: null, choices: null, ...rules },
  value,
  defaultValue: value,
  texts: { en: { name: `Name of ${key}`, help: `Help of ${key}` } },
  version: 3,
  changedAt: "2027-01-01T00:00:00Z",
  ...more,
});

const every = [
  create("a.switch", { kind: "Switch" }, "true"),
  create("a.whole", { kind: "WholeNumber", minimum: 1, maximum: 9 }, "5", { defaultValue: "4" }),
  create("a.number", { kind: "Number", minimum: 0.5, maximum: 1.5 }, "1.25"),
  create("a.text", { kind: "Text", maximumLength: 20 }, "BD", { service: "gateway" }),
  create("a.choice", { kind: "Choice", choices: ["low", "high"] }, "low", { texts: {} }),
];

const start = (settings: Setting[], permissions = ["settings.view", "settings.change"]) =>
  new FakeServer(permissions)
    .on("GET /admin/settings", () => settings)
    .on("PUT /admin/settings", () => settings[0]);

afterEach(() => vi.useRealTimers());

describe("settings", () => {
  it("show every kind, grouped by service", async () => {
    start(every);
    await open("/settings");

    const group = await screen.findByRole("region", { name: "Accounts and codes" });
    expect(within(group).getAllByRole("article")).toHaveLength(4);
    expect(screen.getByRole("region", { name: "Request limits" })).toHaveTextContent("BD");
    expect(within(screen.getByRole("article", { name: "Name of a.switch" })).getByText("On")).toBeVisible();
    expect(screen.getByText("(usually 4)")).toBeVisible();
    expect(screen.getByRole("article", { name: "a.choice" })).toBeVisible();
  });

  it.each([
    ["Name of a.switch", "Off", "false"],
    ["a.choice", "high", "high"],
  ])("choose a new value for %s", async (name, choice, value) => {
    const server = start(every);
    const user = await open("/settings");
    await user.click(await screen.findByRole("button", { name: `Change ${name}` }));

    await user.selectOptions(screen.getByLabelText("Value"), choice);
    await user.type(screen.getByLabelText("Reason"), "Better");
    await user.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("PUT /admin/settings")[0]?.body).toMatchObject({
      value,
      version: 3,
      reason: "Better",
    });
  });

  it.each([
    ["a.whole", "7", "From 1 to 9."],
    ["a.number", "0.75", "From 0.5 to 1.5."],
    ["a.text", "BD,IN", "At most 20 letters."],
  ])("type a new value for %s", async (key, value, help) => {
    const server = start(every);
    const user = await open("/settings");
    await user.click(await screen.findByRole("button", { name: `Change Name of ${key}` }));

    const field = screen.getByLabelText("Value");
    expect(field).toHaveAccessibleDescription(help);
    await user.clear(field);
    await user.type(field, value);
    await user.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("PUT /admin/settings")[0]?.body).toMatchObject({ key, value });
  });

  it("explain a value beyond the limits", async () => {
    start(every).on(
      "PUT /admin/settings",
      () => new Refusal(400, { code: "settings.too_large", field: "value", details: { maximum: 9 } }),
    );
    const user = await open("/settings");
    await user.click(await screen.findByRole("button", { name: "Change Name of a.whole" }));
    await user.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("Enter 9 or less.")).toBeVisible();
    expect(screen.getByLabelText("Value")).toBeInvalid();
  });

  it("keep the version that was seen, even when a newer one arrives while typing", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const server = start(every);
    const user = await open("/settings");
    await user.click(await screen.findByRole("button", { name: "Change Name of a.text" }));
    server.on("GET /admin/settings", () => every.map((setting) => ({ ...setting, version: 4, value: "IN" })));
    await act(() => vi.advanceTimersByTimeAsync(31_000));

    await user.click(screen.getByRole("button", { name: "Save" }));

    expect(server.sent("PUT /admin/settings")[0]?.body).toMatchObject({ value: "BD", version: 3 });
  });

  it("appear by themselves when a service adds one", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const server = start(every);
    await open("/settings");
    await screen.findByText("5 of 5 settings");
    server.on("GET /admin/settings", () => [
      ...every,
      create("rides.new", { kind: "Switch" }, "false", { service: "rides" }),
    ]);

    await act(() => vi.advanceTimersByTimeAsync(31_000));

    expect(screen.getByRole("region", { name: "rides" })).toBeVisible();
  });

  it("are found by name, help or key", async () => {
    start(every);
    const user = await open("/settings");
    await user.type(await screen.findByLabelText("Search"), " HELP of a.wh");
    expect(await screen.findByText("1 of 5 settings")).toBeVisible();

    await user.clear(screen.getByLabelText("Search"));
    await user.type(screen.getByLabelText("Search"), "nothing like this");
    expect(screen.getByText("0 of 5 settings")).toBeVisible();
  });

  it("can only be read without the permission", async () => {
    start(every, ["settings.view"]).on("GET /admin/settings/a.text/history", () => ({
      items: [
        {
          version: 2,
          value: "BD",
          changedAt: "2027-01-01T00:00:00Z",
          changedBy: "x",
          changedByName: null,
          reason: null,
          undoes: null,
        },
      ],
      hasMore: false,
    }));
    const user = await open("/settings");

    await user.click(await screen.findByRole("button", { name: "History of Name of a.text" }));

    expect(await screen.findByRole("cell", { name: "x" })).toBeVisible();
    expect(screen.queryByRole("button", { name: "Undo change 2" })).toBeNull();
    expect(screen.queryByRole("button", { name: /^Change/ })).toBeNull();
  });
});

describe("the history", () => {
  const change = (version: number, more = {}) => ({
    version,
    value: String(version),
    changedAt: "2027-01-01T00:00:00Z",
    changedBy: "p",
    changedByName: "Amina",
    reason: `Reason ${version}`,
    undoes: null,
    ...more,
  });

  it("shows who and why, and undoes a change", async () => {
    let items = [change(2), change(1, { changedBy: null, changedByName: null, reason: null })];
    const setting = create("a.whole", { kind: "WholeNumber", minimum: 1, maximum: 9 }, "2", { version: 2 });
    const server = start([setting])
      .on("GET /admin/settings/a.whole/history", () => ({ items, hasMore: false }))
      .on("POST /admin/settings/undo", () => {
        items = [change(3, { undoes: 2, value: "1" }), ...items];
        return setting;
      });
    const user = await open("/settings");
    await user.click(await screen.findByRole("button", { name: "History of Name of a.whole" }));

    expect(await screen.findByRole("cell", { name: "Amina" })).toBeVisible();
    expect(screen.getByText("The system")).toBeVisible();
    expect(screen.queryByRole("button", { name: "Undo change 1" })).toBeNull();
    await user.click(screen.getByRole("button", { name: "Undo change 2" }));
    await user.type(screen.getByLabelText("Reason"), "Mistake");
    await user.click(screen.getByRole("button", { name: "Undo" }));

    expect(await screen.findByText("(undid change 2)")).toBeVisible();
    expect(server.sent("POST /admin/settings/undo")[0]?.body).toEqual({
      key: "a.whole",
      change: 2,
      version: 2,
      reason: "Mistake",
    });
  });
});
