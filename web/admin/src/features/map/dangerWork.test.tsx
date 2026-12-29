import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { danger, startWithDangers } from "@/testing/dangers.ts";
import { open, Refusal } from "@/testing/server.tsx";
import { type Danger, metresBetween } from "./dangers.ts";

const rights = ["dangers.view", "dangers.change", "audit.view"];

const at = (latitude: number, more = {}) => ({
  details: { place: { latitude, longitude: 90.4 }, ...more },
});

async function openWork(name: string, position = 0) {
  const user = await open("/map");
  const details = await screen.findAllByRole("button", { name: /^Details of/ });
  await user.click(details[position] as HTMLElement);
  await user.click(await screen.findByRole("button", { name }));
  return user;
}

const change = (version: number, kind: string, facts: Danger, reason = "Seen") => ({
  version,
  kind,
  facts,
  changedAt: "2027-01-01T00:00:00Z",
  changedBy: "someone",
  reason,
});

describe("the history of a danger", () => {
  const first = danger("a");
  const deeper = danger("a", {
    version: 2,
    details: { size: { ...sizeOf(first), depthCm: 12 }, note: "Deep" },
  });

  function sizeOf({ details }: Danger) {
    return details.size ?? { depthCm: null, widthCm: null, lengthCm: null, sharpEdge: false };
  }

  const start = (kind = "Changed", permissions = rights) =>
    startWithDangers([deeper], permissions).on("GET /admin/dangers/a/history", () => ({
      items: [change(2, kind, deeper), change(1, "Added", first, "New")],
      hasMore: false,
    }));

  it("shows only what each change changed", async () => {
    start();
    await openWork("History");

    const rows = within(await screen.findByRole("region", { name: "History" })).getAllByRole("row");
    expect(
      within(rows[1] as HTMLElement)
        .getAllByRole("listitem")
        .map((item) => item.textContent),
    ).toEqual(["Depth in centimetres 12", "Note Deep"]);
    expect(within(rows[2] as HTMLElement).queryAllByRole("listitem")).toHaveLength(0);
    expect(rows[2]).toHaveTextContent("New");
    expect(screen.getByRole("link", { name: "See who did this" })).toHaveAttribute("href", "/audit?target=a");
  });

  it("undoes the last change", async () => {
    const server = start().on("POST /admin/dangers/undo", () => first);
    const user = await openWork("History");
    await user.click(await screen.findByRole("button", { name: "Undo the last change" }));
    await user.type(screen.getByLabelText("Reason"), "Wrong hole");
    await user.click(screen.getByRole("button", { name: "Undo" }));

    await waitFor(() =>
      expect(server.sent("POST /admin/dangers/undo")[0]?.body).toEqual({
        id: "a",
        version: 2,
        reason: "Wrong hole",
      }),
    );
    await waitFor(() => expect(screen.queryByLabelText("Reason")).toBeNull());
  });

  it("tells why a change can't be undone any more", async () => {
    start().on("POST /admin/dangers/undo", () => new Refusal(409, { code: "dangers.changed_later" }));
    const user = await openWork("History");
    await user.click(await screen.findByRole("button", { name: "Undo the last change" }));
    await user.click(screen.getByRole("button", { name: "Undo" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("changed later");
  });

  it.each([
    ["after an undo", "Undone", rights],
    ["without the right", "Changed", ["dangers.view"]],
  ])("offers no undo %s", async (_, kind, permissions) => {
    start(kind, permissions);
    await openWork("History");

    expect(await screen.findByRole("region", { name: "History" })).toBeVisible();
    expect(screen.queryByRole("button", { name: "Undo the last change" })).toBeNull();
    expect(screen.queryAllByRole("link", { name: "See who did this" })).toHaveLength(
      permissions.includes("audit.view") ? 1 : 0,
    );
  });
});

describe("merging", () => {
  const dangers = [
    danger("a", { version: 5 }),
    danger("far", at(23.9)),
    danger("near", { ...at(23.8001), version: 3 }),
  ];

  it("lists the nearest first, and merges the chosen ones with their versions", async () => {
    const server = startWithDangers(dangers, rights).on("POST /admin/dangers/merge", () => dangers[0]);
    const user = await openWork("Merge");
    const choices = await screen.findAllByRole("checkbox");
    expect(choices.map((choice) => choice.closest("label")?.textContent)).toEqual([
      expect.stringContaining("11 metres away"),
      expect.stringContaining("11119 metres away"),
    ]);
    expect(server.sent("GET /admin/dangers/points").at(-1)?.query.get("type")).toBe("pothole");
    await user.click(choices[0] as HTMLElement);
    await user.click(choices[1] as HTMLElement);
    await user.click(choices[1] as HTMLElement);
    await user.type(screen.getByLabelText("Reason"), "The same hole");
    await user.click(screen.getByRole("button", { name: "Merge" }));

    await waitFor(() =>
      expect(server.sent("POST /admin/dangers/merge")[0]?.body).toEqual({
        id: "a",
        version: 5,
        others: [{ id: "near", version: 3 }],
        reason: "The same hole",
      }),
    );
    await waitFor(() => expect(screen.queryByRole("region", { name: "Merge" })).toBeNull());
  });

  it("chooses on the map too, also one that isn't among the nearest", async () => {
    startWithDangers(
      [
        ...Array.from({ length: 12 }, (_, number) => danger(`n${number}`, at(23.8 + number / 1000))),
        ...dangers,
      ],
      rights,
    );
    await openWork("Merge");
    await waitFor(() => expect(screen.getAllByRole("checkbox")).toHaveLength(10));

    fireEvent.click(document.querySelector('.test-map circle[data-id="far"]') as Element);

    await waitFor(() => expect(screen.getAllByRole("checkbox")).toHaveLength(11));
    expect(screen.getByRole("checkbox", { checked: true }).closest("label")).toHaveTextContent("23.90000");
    await waitFor(() => expect(document.querySelector('circle[data-id="far"]')).toHaveClass("pin"));
  });

  it("says when there is nothing to merge with, and shows a refusal", async () => {
    startWithDangers([danger("a")], rights).on(
      "POST /admin/dangers/merge",
      () => new Refusal(400, { code: "dangers.others_needed", field: "others" }),
    );
    const user = await openWork("Merge");
    expect(await screen.findByText("There is no other danger of this type.")).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Merge" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Choose at least one other danger");
  });

  it("leads from a merged danger to the one it became", async () => {
    startWithDangers([danger("a"), danger("b", { ...at(23.81), state: "Merged", mergedInto: "a" })], rights);
    await openWork("Show the danger it was merged into", 1);

    expect(await screen.findByRole("dialog", { name: /23.80000/ })).toBeVisible();
  });
});

describe("splitting", () => {
  const route = "POST /admin/dangers/split";

  async function clickMap(clientX: number, clientY: number) {
    const picture = await screen.findByRole("img", { name: /Test map/ });
    vi.spyOn(picture, "getBoundingClientRect").mockReturnValue(new DOMRect(0, 0, 200, 200));
    fireEvent.click(picture, { clientX, clientY });
  }

  it("makes parts that keep the other details", async () => {
    const known = danger("a", { version: 2, details: { note: "Two holes", direction: null } });
    const server = startWithDangers([known], rights).on(route, () => []);
    const user = await openWork("Split");
    await clickMap(100, 100);
    await user.click(screen.getAllByLabelText("The map moves this part")[0] as HTMLElement);
    await clickMap(100, 50);
    await user.type(screen.getAllByLabelText("Depth in centimetres")[1] as HTMLElement, "{Backspace}3");
    await user.type(screen.getByLabelText("Reason"), "Two of them");
    await user.click(screen.getByRole("button", { name: "Split" }));

    await waitFor(() => expect(server.sent(route)).toHaveLength(1));
    const moved = expect.closeTo(23.8 + 360 / 2 ** 11 / 4, 5);
    expect(server.sent(route)[0]?.body).toEqual({
      id: "a",
      version: 2,
      reason: "Two of them",
      parts: [
        { ...known.details, place: { latitude: moved, longitude: 90.4 } },
        { ...known.details, size: { ...known.details.size, depthCm: 3 } },
      ],
    });
  });

  it("adds and removes parts, but never goes below two", async () => {
    startWithDangers([danger("a")], rights);
    const user = await openWork("Split");
    expect(await screen.findAllByRole("group")).toHaveLength(2);
    expect(screen.queryByRole("button", { name: /^Remove part/ })).toBeNull();
    await user.click(screen.getByRole("button", { name: "Add a part" }));
    await user.click(screen.getByRole("button", { name: "Add a part" }));
    const depths = screen.getAllByLabelText("Depth in centimetres");
    await user.type(depths[3] as HTMLElement, "7");
    await user.click(screen.getByRole("button", { name: "Remove part 2" }));

    expect(screen.getAllByRole("group")).toHaveLength(3);
    expect(screen.getAllByLabelText("Depth in centimetres")[2]).toHaveValue(87);
    expect(screen.getAllByRole("radio")[2]).toBeChecked();
    await user.click(screen.getByRole("button", { name: "Remove part 3" }));
    expect(screen.getAllByRole("radio")[1]).toBeChecked();
    expect(screen.queryByRole("button", { name: /^Remove part/ })).toBeNull();
  });

  it("shows a problem at the part that has it", async () => {
    startWithDangers([danger("a", { details: { type: "road_block", size: null } })], rights).on(
      route,
      () => new Refusal(400, { code: "request.required", field: "parts[1].place.latitude" }),
    );
    const user = await openWork("Split");
    expect(screen.queryByLabelText("Depth in centimetres")).toBeNull();
    await user.click(await screen.findByRole("button", { name: "Split" }));

    await waitFor(() => expect(screen.getAllByLabelText("Latitude")[1]).toBeInvalid());
    expect(screen.getAllByLabelText("Latitude")[0]).toBeValid();
    expect(screen.queryByRole("alert")).toBeNull();
  });
});

describe("the distance between two places", () => {
  it.each([
    [{ latitude: 23.8, longitude: 90.4 }, { latitude: 23.8, longitude: 90.4 }, 0],
    [{ latitude: 23.8, longitude: 90.4 }, { latitude: 23.801, longitude: 90.4 }, 111.2],
    [{ latitude: 23.8, longitude: 90.4 }, { latitude: 23.8, longitude: 90.401 }, 101.7],
  ])("is right from %o to %o", (from, to, metres) => {
    expect(metresBetween(from, to)).toBeCloseTo(metres, 0);
  });
});

describe("a danger that is opened again", () => {
  it("waits for its newest version before it offers any step", async () => {
    const first = danger("a");
    const server = startWithDangers([first], ["dangers.view", "dangers.change"]);
    const user = await open("/map");
    const details = await screen.findByRole("button", { name: /^Details of/ });
    await user.click(details);
    await user.click(await screen.findByRole("button", { name: "Close" }));
    let answer: (value: unknown) => void = () => {};
    server.on("GET /admin/dangers/a", () => new Promise((resolve) => (answer = resolve)));

    await user.click(details);

    expect(screen.queryByRole("button", { name: "Split" })).toBeNull();
    answer({ ...first, version: 2 });
    expect(await screen.findByRole("button", { name: "Split" })).toBeVisible();
  });
});

describe("the visits to a danger", () => {
  const visit = (id: string, result: string) => ({
    id,
    result,
    accuracyMetres: 6,
    seenAt: "2027-01-01T00:00:00Z",
    file: { id: `photo-${id}`, kind: "Picture", state: "Checked", refusal: null, hidden: false },
  });

  async function openDetails(permissions: string[], items: unknown[]) {
    const server = startWithDangers([danger("a")], permissions).on("GET /admin/holes/a/visits", () => ({
      items,
      hasMore: false,
    }));
    const user = await open("/map");
    await user.click((await screen.findAllByRole("button", { name: /^Details of/ }))[0] as HTMLElement);
    await screen.findByRole("button", { name: "History" });
    return server;
  }

  it("shows what each visitor saw", async () => {
    await openDetails([...rights, "reports.review"], [visit("2", "Repaired"), visit("1", "Found")]);
    const rows = within(await screen.findByRole("region", { name: "Visits" })).getAllByRole("row");
    expect(rows[1]).toHaveTextContent("Repaired");
    expect(rows[2]).toHaveTextContent("Still there");
  });

  it("says when nobody was there", async () => {
    await openDetails([...rights, "reports.review"], []);
    expect(await screen.findByText("Nobody has visited this danger yet.")).toBeVisible();
  });

  it("asks for no pictures without the right to see them", async () => {
    const server = await openDetails(rights, []);
    expect(server.sent("GET /admin/holes/a/visits")).toHaveLength(0);
  });
});
