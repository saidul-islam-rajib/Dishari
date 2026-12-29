import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { Setting, SettingRules } from "@/features/settings/settings.ts";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import { findFirst, moveWay, readWays } from "./signUp.ts";

const create = (key: string, value: string, rules: Partial<SettingRules> = { kind: "Switch" }): Setting => ({
  key,
  service: "accounts",
  rules: { kind: "Text", minimum: null, maximum: null, maximumLength: null, choices: null, ...rules },
  value,
  defaultValue: value,
  texts: { en: { name: `Name of ${key}`, help: `Help of ${key}` } },
  version: 3,
  changedAt: "2026-12-29T10:00:00Z",
});

const build = ({
  order = "WhatsApp, Sms, Email, Call",
  contact = "Either",
  on = ["whatsapp", "sms", "email"],
} = {}) => [
  create("codes.order", order, { kind: "Text", maximumLength: 100 }),
  create("accounts.sign_up_with", contact, { kind: "Choice", choices: ["Number", "Email", "Either"] }),
  create("codes.digits", "6", { kind: "WholeNumber", minimum: 4, maximum: 8 }),
  ...["whatsapp", "sms", "email", "call", "pigeon"].map((way) =>
    create(`codes.${way}_on`, String(on.includes(way))),
  ),
];

const start = (settings = build(), permissions = ["settings.view", "settings.change"]) =>
  new FakeServer(permissions)
    .on("GET /admin/settings", () => settings)
    .on("PUT /admin/settings", () => settings[0]);

const save = async (user: Awaited<ReturnType<typeof open>>) => {
  await user.type(screen.getByLabelText("Reason"), "Better");
  await user.click(screen.getByRole("button", { name: "Save" }));
};

describe("sign-up and codes", () => {
  it("show the ways in their order and what a new person sees", async () => {
    start();
    await open("/sign-up");

    const ways = within(await screen.findByRole("region", { name: "How we send the code" }));
    expect(ways.getAllByRole("article").map((card) => card.getAttribute("aria-label"))).toEqual([
      "WhatsApp",
      "SMS",
      "Email",
      "Phone call",
    ]);
    expect(ways.getByRole("article", { name: "WhatsApp" })).toHaveTextContent("Used first");
    expect(ways.getByRole("article", { name: "Phone call" })).toHaveTextContent("Off");
    expect(screen.getByRole("region", { name: "What a new person sees" })).toHaveTextContent(
      "They type their phone number and get the code by WhatsApp.They can also choose SMS.",
    );
    expect(screen.queryByRole("button", { name: "Move up: WhatsApp" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Move down: Phone call" })).toBeNull();
    expect(screen.getByRole("article", { name: "Name of codes.digits" })).toBeVisible();
  });

  it.each([
    ["Move up: SMS", "codes.order", "Sms, WhatsApp, Email, Call"],
    ["Move down: WhatsApp", "codes.order", "Sms, WhatsApp, Email, Call"],
    ["Switch off: SMS", "codes.sms_on", "false"],
    ["Switch on: Phone call", "codes.call_on", "true"],
  ])("%s with a reason", async (name, key, value) => {
    const server = start();
    const user = await open("/sign-up");
    await user.click(await screen.findByRole("button", { name }));
    expect(screen.getByRole("dialog", { name })).toBeVisible();
    await save(user);

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("PUT /admin/settings")[0]?.body).toEqual({ key, value, version: 3, reason: "Better" });
  });

  it("explain why the last way stays on", async () => {
    start(build({ on: ["whatsapp"] })).on(
      "PUT /admin/settings",
      () => new Refusal(400, { code: "codes.last_channel", field: "value" }),
    );
    const user = await open("/sign-up");
    await user.click(await screen.findByRole("button", { name: "Switch off: WhatsApp" }));
    await save(user);

    expect(await screen.findByText(/One way that reaches a phone number must stay on/)).toBeVisible();
  });

  it("change nothing without the right", async () => {
    start(build(), ["settings.view"]);
    await open("/sign-up");

    expect(await screen.findByRole("button", { name: "History of WhatsApp" })).toBeVisible();
    expect(screen.queryByRole("button", { name: /^(Switch|Move|Change)/ })).toBeNull();
  });

  it("name a new way as the service does, until a text exists", async () => {
    start(build({ order: "Pigeon, WhatsApp", on: ["pigeon"] }));
    await open("/sign-up");

    expect(await screen.findByRole("article", { name: "Pigeon" })).toHaveTextContent("Used first");
  });

  it("show an email first when admins put it first", () => {
    const order = "Email, Sms, WhatsApp, Call";

    expect(findFirst(build({ order }))).toMatchObject({ asksEmail: true, ways: [{ name: "Email" }] });
    expect(findFirst(build({ order, contact: "Number" }))).toMatchObject({
      asksEmail: false,
      ways: [{ name: "Sms" }, { name: "WhatsApp" }],
    });
    expect(findFirst(build({ contact: "Email" })).asksEmail).toBe(true);
    expect(findFirst([])).toEqual({ asksEmail: false, ways: [] });
  });

  it("read and move any way that a service adds", () => {
    const ways = readWays(build({ order: " Pigeon ,Sms,", on: ["sms"] }));

    expect(ways.map(({ name, isOn }) => [name, isOn])).toEqual([
      ["Pigeon", false],
      ["Sms", true],
    ]);
    expect(moveWay(ways, "Pigeon", 1)).toBe("Sms, Pigeon");
  });
});
