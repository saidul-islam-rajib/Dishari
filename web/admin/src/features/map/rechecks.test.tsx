import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { danger, startWithDangers } from "@/testing/dangers.ts";
import { open } from "@/testing/server.tsx";

const rights = ["dangers.view", "dangers.change"];
const old = danger("a", { recheckAt: "2027-01-02T00:00:00Z", filled: true, wrongWarnings: 2 });

const start = (items = [old], hasMore = false) =>
  startWithDangers([old], rights).on("GET /admin/dangers/rechecks", () => ({ items, hasMore }));

describe("dangers to check again", () => {
  it("leads to the danger, where it is confirmed", async () => {
    const server = start().on("POST /admin/dangers/confirm", () => old);
    const user = await open("/rechecks");
    const rows = within(await screen.findByRole("region", { name: "Check again" })).getAllByRole("row");
    expect(rows[1]).toHaveTextContent(/Jan 2, 2027.*2.*Jan 1, 2027.*Yes/);
    await user.click(screen.getByRole("link", { name: /^Pothole at/ }));
    const dialog = await screen.findByRole("dialog", { name: /^Pothole at/ });
    expect(await within(dialog).findByText("Riders who called the warning wrong")).toBeVisible();
    await user.click(await within(dialog).findByRole("button", { name: "It is still there" }));
    await user.click(within(dialog).getByRole("button", { name: "It is still there" }));

    await waitFor(() => expect(server.sent("POST /admin/dangers/confirm")).toHaveLength(1));
    await user.click(await within(dialog).findByRole("button", { name: "Close" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    await user.selectOptions(screen.getByLabelText("State"), "Repaired");
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("says when there is nothing to check", async () => {
    start([]);
    await open("/rechecks");

    expect(await screen.findByText("There is nothing to check again.")).toBeVisible();
    expect(screen.queryByText(/There are more/)).toBeNull();
  });

  it("says when there are more than it shows", async () => {
    const server = start([old], true);
    await open("/rechecks");

    expect(await screen.findByText(/There are more/)).toBeVisible();
    expect(server.sent("GET /admin/dangers/rechecks")[0]?.query.get("size")).toBe("100");
  });
});
