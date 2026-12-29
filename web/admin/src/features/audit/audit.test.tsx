import { screen, waitFor } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { showTextSize } from "@/shared/textSize.ts";
import { FakeServer, open } from "@/testing/server.tsx";

const record = (number: number, more = {}) => ({
  id: `a${number}`,
  at: "2027-01-01T00:00:00Z",
  by: "p1",
  byName: "Karim",
  action: "settings.change",
  target: `key.${number}`,
  targetName: `key.${number}`,
  reason: "Better",
  failures: [],
  ...more,
});

const start = (items: unknown[]) =>
  new FakeServer(["audit.view"]).on("GET /admin/audit", () => ({ items, hasMore: false }));

describe("the record of actions", () => {
  it("shows who did what and why it was stopped", async () => {
    start([
      record(1),
      record(2, {
        byName: null,
        action: "brand.new",
        failures: ["request.not_allowed"],
        target: "",
        targetName: "",
      }),
    ]);
    await open("/audit");

    expect(await screen.findByRole("cell", { name: "Changed a setting" })).toBeVisible();
    expect(screen.getByRole("cell", { name: "brand.new" })).toBeVisible();
    expect(screen.getByRole("button", { name: "Show only p1" })).toBeVisible();
    expect(screen.getByText(/^Stopped: /)).toBeVisible();
  });

  it("is filtered by action, time, person and target", async () => {
    const server = start([record(1)]);
    const user = await open("/audit");
    await user.selectOptions(await screen.findByLabelText("Action"), "Changed a setting");
    await user.click(await screen.findByRole("button", { name: "Show only Karim" }));
    await user.click(await screen.findByRole("button", { name: "Show only key.1" }));
    await user.type(screen.getByLabelText("From"), "2027-01-01T10:00");

    await waitFor(() =>
      expect(Object.fromEntries(server.sent("GET /admin/audit").at(-1)?.query ?? [])).toEqual({
        action: "settings.change",
        by: "p1",
        target: "key.1",
        from: new Date("2027-01-01T10:00").toISOString(),
      }),
    );
    await user.click(await screen.findByRole("button", { name: "Stop showing only Karim" }));
    await waitFor(() => expect(server.sent("GET /admin/audit").at(-1)?.query.has("by")).toBe(false));
  });

  it("opens with the filters in its address, and says when nothing matches", async () => {
    const server = start([]);
    await open("/audit?by=gone&from=wrong");

    expect(await screen.findByText("No records match.")).toBeVisible();
    expect(screen.getByRole("button", { name: "Stop showing only gone" })).toBeVisible();
    expect(server.sent("GET /admin/audit")[0]?.query.get("by")).toBe("gone");
  });

  it("continues over many pages with the same filters", async () => {
    const server = start([]).on("GET /admin/audit", ({ query }) => {
      const page = Number(query.get("before")?.slice(1) ?? 0);
      return { items: [record(page + 1)], hasMore: page < 3 };
    });
    const user = await open("/audit?by=p1");

    for (let page = 0; page < 3; page += 1) {
      await user.click(await screen.findByRole("button", { name: "Show more" }));
      await screen.findByRole("button", { name: `Show only key.${page + 2}` });
    }

    expect(screen.getAllByRole("row")).toHaveLength(5);
    expect(server.sent("GET /admin/audit").every((call) => call.query.get("by") === "p1")).toBe(true);
    expect(screen.queryByRole("button", { name: "Show more" })).toBeNull();
  });
});

describe("the text size", () => {
  it("grows everywhere and is remembered", async () => {
    start([]);
    const user = await open("/audit");
    await user.selectOptions(await screen.findByLabelText("Text size"), "Largest text");
    expect(document.documentElement.style.fontSize).toBe("200%");

    document.documentElement.style.fontSize = "";
    showTextSize();
    expect(document.documentElement.style.fontSize).toBe("200%");
  });

  it("ignores a damaged choice", () => {
    localStorage.setItem("text-size", "9000px");
    showTextSize();
    expect(document.documentElement.style.fontSize).toBe("100%");
  });
});
