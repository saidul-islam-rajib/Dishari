import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { danger, pointOf, startWithDangers } from "@/testing/dangers.ts";
import { open, Refusal } from "@/testing/server.tsx";

const table = () => screen.findByRole("region", { name: "Holes and other dangers" });

describe("the hole map", () => {
  it("shows every danger on the map and in the list", async () => {
    startWithDangers([
      danger("a"),
      danger("b", {
        warns: false,
        confirmation: "Visited",
        details: { type: "road_block", direction: null, place: { latitude: 23.81, longitude: 90.41 } },
      }),
    ]);
    await open("/map");

    const rows = within(await table()).getAllByRole("row");
    expect(rows).toHaveLength(3);
    expect(rows[1]).toHaveTextContent(/Warns riders.*East, 90°.*Not visited/);
    expect(rows[2]).toHaveTextContent(/Doesn't warn.*Both directions.*Visited/);
    await waitFor(() => expect(document.querySelectorAll(".test-map .points .loud")).toHaveLength(1));
    expect(document.querySelectorAll(".test-map .points .quiet")).toHaveLength(1);
    expect(screen.getByRole("status")).toHaveTextContent("2 on the map");
  });

  it("says when there are no holes", async () => {
    startWithDangers([]);
    await open("/map");

    expect(await screen.findByText("Nothing found.")).toBeVisible();
    expect(await screen.findByText("0 on the map")).toBeVisible();
  });

  it("puts thousands of holes on the map and a page of them in the list", async () => {
    const many = Array.from({ length: 5000 }, (_, number) =>
      danger(`d${number}`, { details: { place: { latitude: 23.7 + number / 50_000, longitude: 90.4 } } }),
    );
    const server = startWithDangers([])
      .on("GET /admin/dangers/points", () => many.map(pointOf))
      .on("GET /admin/dangers", ({ query }) => {
        const from = many.findIndex(({ id }) => id === query.get("after")) + 1;
        return { items: many.slice(from, from + 50), hasMore: true };
      });
    const user = await open("/map");

    await waitFor(() => expect(document.querySelectorAll(".points [data-id]")).toHaveLength(5000));
    expect(within(await table()).getAllByRole("row")).toHaveLength(51);
    await user.click(screen.getByRole("button", { name: "Show more" }));
    await waitFor(async () => expect(within(await table()).getAllByRole("row")).toHaveLength(101));
    expect(server.sent("GET /admin/dangers").at(-1)?.query.get("after")).toBe("d49");
  });

  it("filters the map and the list alike, and keeps the filter in the address", async () => {
    const server = startWithDangers([danger("a")]);
    const user = await open("/map?type=pothole&state=nonsense");
    const type = await screen.findByLabelText("Type");
    expect(type).toHaveValue("pothole");
    expect(screen.getByLabelText("State")).toHaveValue("Active");

    await user.selectOptions(screen.getByLabelText("State"), "Ended by itself");
    await user.selectOptions(type, "Every type");

    for (const path of ["GET /admin/dangers", "GET /admin/dangers/points"]) {
      await waitFor(() =>
        expect(Object.fromEntries(server.sent(path).at(-1)?.query ?? [])).toEqual({ ended: "true" }),
      );
    }
  });

  it("opens a danger from the map", async () => {
    startWithDangers([danger("a", { details: { note: "Near the bridge", nearOtherRoad: true } })]);
    await open("/map");
    await waitFor(() => expect(document.querySelector(".points [data-id]")).not.toBeNull());

    fireEvent.click(document.querySelector(".points [data-id]") as Element);

    const dialog = await screen.findByRole("dialog", { name: /at 23.80000, 90.40000$/ });
    expect(await within(dialog).findByText("Near the bridge")).toBeVisible();
    expect(within(dialog).getByText("Close to another road or level")).toBeVisible();
    expect(within(dialog).queryByText("Length in centimetres")).toBeNull();
  });

  it("is used with the keyboard alone", async () => {
    startWithDangers([danger("a")]);
    const user = await open("/map");
    const details = await screen.findByRole("button", { name: /^Details of/ });

    for (let presses = 0; presses < 40 && document.activeElement !== details; presses += 1) {
      await user.tab();
    }

    expect(details).toHaveFocus();
    await user.keyboard("{Enter}");
    expect(await screen.findByText("Depth in centimetres")).toBeVisible();
    within(screen.getByRole("dialog")).getByRole("button", { name: "Close" }).focus();
    await user.keyboard("{Enter}");
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  });

  it("keeps the list when the map can't be loaded", async () => {
    startWithDangers([danger("a")])
      .on("GET /settings", () => new Refusal(400, { code: "request.unexpected" }))
      .on("GET /admin/dangers/points", () => new Refusal(400, { code: "request.unexpected" }));
    await open("/map");

    expect(within(await table()).getAllByRole("row")).toHaveLength(2);
    expect((await screen.findAllByRole("alert")).length).toBeGreaterThan(0);
    expect(document.querySelector(".test-map")).toBeNull();
  });

  it("is closed to people without the right", async () => {
    const server = startWithDangers([danger("a")], ["staff.view"]);
    await open("/map");

    expect(await screen.findByRole("heading", { name: "You can't open this page" })).toBeVisible();
    expect(server.sent("GET /admin/dangers")).toHaveLength(0);
  });
});
