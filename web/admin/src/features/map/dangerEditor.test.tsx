import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import type { UserEvent } from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { danger, startWithDangers } from "@/testing/dangers.ts";
import { open, Refusal } from "@/testing/server.tsx";

const rights = ["dangers.view", "dangers.change"];
const add = "POST /admin/dangers";
const put = "PUT /admin/dangers";

async function openEditor() {
  const user = await open("/map");
  await user.click(await screen.findByRole("button", { name: "Add a danger" }));
  await screen.findByRole("region", { name: "Add a danger" });
  return user;
}

async function fill(user: UserEvent, values: Record<string, string>) {
  for (const [label, value] of Object.entries(values)) {
    const field = screen.getByLabelText(label);
    await user.clear(field);
    await user.type(field, value);
  }
}

async function clickMap(clientX: number, clientY: number) {
  const picture = await screen.findByRole("img", { name: /Test map/ });
  vi.spyOn(picture, "getBoundingClientRect").mockReturnValue(new DOMRect(0, 0, 200, 200));
  fireEvent.click(picture, { clientX, clientY });
}

const place = { Latitude: "23.8", Longitude: "90.4" };
const whole = { ...place, "Direction of travel": "90", "Depth in centimetres": "9", Reason: "Seen" };

describe("adding and changing a danger", () => {
  it("adds a hole where the map was clicked", async () => {
    const server = startWithDangers([], rights).on(add, () => danger("new"));
    const user = await openEditor();
    expect(screen.getByRole("heading", { name: "Add a danger" })).toHaveFocus();
    await clickMap(100, 100);
    expect(screen.getByLabelText("Latitude")).toHaveValue(23.8);
    await clickMap(150, 100);
    await user.type(screen.getByLabelText("Direction of travel"), "45");
    expect(screen.getByText("North-east, 45°")).toBeVisible();
    await waitFor(() =>
      expect(document.querySelector(".test-map line.arrow")?.getAttribute("transform")).toMatch(
        /^rotate\(45 /,
      ),
    );
    await user.selectOptions(screen.getByLabelText("Lane"), "Right lane");
    await user.selectOptions(screen.getByLabelText("Road level"), "On a flyover or bridge");
    await user.click(screen.getByLabelText("Close to another road or level"));
    await user.click(screen.getByLabelText("It has a sharp edge"));
    await fill(user, { "Depth in centimetres": "9", Reason: "Seen today" });
    expect(screen.getByText(/Don't write names/)).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(screen.queryByRole("region", { name: "Add a danger" })).toBeNull());
    expect(server.sent(add)[0]?.body).toEqual({
      id: expect.stringMatching(/^[\da-f-]{36}$/),
      reason: "Seen today",
      danger: {
        type: "pothole",
        place: { latitude: 23.8, longitude: expect.closeTo(90.4 + 360 / 2 ** 11 / 4, 5) },
        direction: 45,
        lane: "Right",
        road: "Main",
        height: "Raised",
        nearOtherRoad: true,
        size: { depthCm: 9, widthCm: null, lengthCm: null, sharpEdge: true },
        chosenLevel: null,
        source: "Team",
        note: null,
      },
    });
  });

  it("asks no size of a type without one, and can cover both directions", async () => {
    const server = startWithDangers([], rights).on(add, () => danger("new"));
    const user = await openEditor();
    await user.selectOptions(screen.getByRole("combobox", { name: "Type" }), "road_block");
    expect(screen.queryByLabelText("Depth in centimetres")).toBeNull();
    await user.click(screen.getByLabelText("It is met in both directions"));
    expect(screen.queryByLabelText("Direction of travel")).toBeNull();
    await fill(user, { ...place, Reason: "Closed" });
    await user.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() =>
      expect(server.sent(add)[0]?.body).toMatchObject({
        danger: { type: "road_block", direction: null, size: null, chosenLevel: null },
      }),
    );
  });

  it("never takes a missing direction for both directions", async () => {
    const server = startWithDangers([], rights).on(add, () => danger("new"));
    const user = await openEditor();
    await fill(user, { ...place, Reason: "Seen" });
    await user.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("Fill in this field.")).toBeVisible();
    expect(screen.getByLabelText("Direction of travel")).toHaveFocus();
    expect(server.sent(add)).toHaveLength(0);
  });

  it("turns the direction with the arrow keys and names it all around", async () => {
    startWithDangers([], rights);
    const user = await openEditor();
    const names = {
      0: "North, 0°",
      22: "North, 22°",
      23: "North-east, 23°",
      338: "North, 338°",
      270: "West, 270°",
    };

    for (const [degrees, name] of Object.entries(names)) {
      await fill(user, { "Direction of travel": degrees });
      expect(screen.getByText(name)).toBeVisible();
    }

    expect(screen.getByLabelText("Direction of travel")).toHaveAttribute("step", "1");
    expect(screen.getByLabelText("Latitude")).toHaveAttribute("step", "0.00001");
  });

  it("keeps everything when the connection is lost, and sends the same danger again", async () => {
    const server = startWithDangers([], rights);
    const answer = vi.fn().mockRejectedValueOnce(new TypeError("offline")).mockResolvedValue(danger("new"));
    server.on(add, answer);
    const user = await openEditor();
    await fill(user, whole);
    await user.click(screen.getByRole("button", { name: "Save" }));
    expect(await screen.findByRole("alert")).toHaveTextContent(/connection/i);
    expect(screen.getByLabelText("Latitude")).toHaveValue(23.8);
    expect(screen.getByLabelText("Reason")).toHaveValue("Seen");

    await user.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(screen.queryByRole("region", { name: "Add a danger" })).toBeNull());
    const [first, second] = server.sent(add);
    expect(second?.body).toEqual(first?.body);
  });

  it("shows each problem beside its field, or above when it has none", async () => {
    startWithDangers([], rights).on(
      add,
      () =>
        new Refusal(
          400,
          { code: "dangers.outside_area", field: "place" },
          { code: "dangers.wrong_size", field: "size.depthCm", details: { maximum: 300 } },
        ),
    );
    const user = await openEditor();
    await fill(user, { ...whole, "Depth in centimetres": "900" });
    await user.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("outside the area");
    expect(screen.getByLabelText("Depth in centimetres")).toBeInvalid();
  });

  it("offers no change to people who can only look", async () => {
    startWithDangers([danger("a")]);
    const user = await open("/map");
    await user.click(await screen.findByRole("button", { name: /^Details of/ }));
    await screen.findByText("Depth in centimetres");
    expect(screen.queryByRole("button", { name: "Add a danger" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Change" })).toBeNull();
    expect(screen.queryByRole("button", { name: "It is repaired" })).toBeNull();
  });

  it("tells when the right was taken away meanwhile", async () => {
    startWithDangers([], rights).on(add, () => new Refusal(403, { code: "request.not_allowed" }));
    const user = await openEditor();
    await fill(user, whole);
    await user.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("You don't have permission");
  });

  it("moves the pin of a danger that is already there", async () => {
    const known = danger("a", {
      version: 4,
      details: { note: "Old note", chosenLevel: "Serious", direction: null, height: "Below" },
    });
    const server = startWithDangers([known], rights).on(put, () => known);
    const user = await open("/map");
    await user.click(await screen.findByRole("button", { name: /^Details of/ }));
    await user.click(await screen.findByRole("button", { name: "Change" }));
    expect(await screen.findByRole("region", { name: "Change this danger" })).toBeVisible();
    await waitFor(() => expect(document.querySelectorAll(".points [data-id]")).toHaveLength(1));
    expect(document.querySelector(".points [data-id]")).toHaveClass("pin");
    await clickMap(100, 50);
    await fill(user, { Reason: "Measured again" });
    await user.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(server.sent(put)).toHaveLength(1));
    const { place: moved, ...rest } = known.details;
    expect(server.sent(put)[0]?.body).toEqual({
      id: "a",
      version: 4,
      reason: "Measured again",
      danger: { ...rest, place: { latitude: expect.closeTo(23.8 + 360 / 2 ** 11 / 4, 5), longitude: 90.4 } },
    });
    expect(moved.latitude).toBe(23.8);
  });

  it("clears the lane, and a danger for both directions has none", async () => {
    const known = danger("a", { details: { direction: 90, lane: "Left" } });
    const server = startWithDangers([known], rights).on(put, () => known);
    const user = await open("/map");
    await user.click(await screen.findByRole("button", { name: /^Details of/ }));
    expect(await screen.findByText("Left lane")).toBeVisible();
    await user.click(await screen.findByRole("button", { name: "Change" }));
    expect(await screen.findByLabelText("Lane")).toHaveValue("Left");
    await user.selectOptions(screen.getByLabelText("Lane"), "Not known, warns the whole side");
    await fill(user, { Reason: "Not sure" });
    await user.click(screen.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(server.sent(put)).toHaveLength(1));
    expect(server.sent(put)[0]?.body).toMatchObject({ danger: { direction: 90, lane: null } });

    await user.click(await screen.findByRole("button", { name: /^Details of/ }));
    await user.click(await screen.findByRole("button", { name: "Change" }));
    await user.click(await screen.findByLabelText("It is met in both directions"));
    expect(screen.queryByLabelText("Lane")).toBeNull();
    await fill(user, { Reason: "Whole road" });
    await user.click(screen.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(server.sent(put)).toHaveLength(2));
    expect(server.sent(put)[1]?.body).toMatchObject({ danger: { direction: null, lane: null } });
  });

  it("changes nothing when it is cancelled, and other dangers don't open meanwhile", async () => {
    const server = startWithDangers([danger("a")], rights);
    const user = await openEditor();
    await waitFor(() => expect(document.querySelector(".test-map .points .loud")).not.toBeNull());
    fireEvent.click(document.querySelector(".test-map .points .loud") as Element);
    expect(screen.queryByRole("dialog")).toBeNull();
    await user.click(screen.getByRole("button", { name: "Cancel" }));

    expect(await screen.findByRole("region", { name: "Holes and other dangers" })).toBeVisible();
    expect(server.sent(add)).toHaveLength(0);
    await waitFor(() => expect(document.querySelector(".test-map .points .pin")).toBeNull());
  });

  it.each([
    ["It is repaired", "repair", {}, {}],
    ["It is still there", "confirm", {}, {}],
    ["It was filled", "fill", {}, { filled: true }],
    ["The filling is gone", "fill", { filled: true }, { filled: false }],
  ])("tells that: %s", async (name, path, state, more) => {
    const route = `POST /admin/dangers/${path}`;
    const server = startWithDangers([danger("a", { version: 3, ...state })], rights).on(
      route,
      () => undefined,
    );
    const user = await open("/map");
    await user.click(await screen.findByRole("button", { name: /^Details of/ }));
    const dialog = await screen.findByRole("dialog");
    await user.click(await within(dialog).findByRole("button", { name }));
    await user.type(within(dialog).getByLabelText("Reason"), "Checked");
    await user.click(within(dialog).getByRole("button", { name }));

    await waitFor(() =>
      expect(server.sent(route)[0]?.body).toEqual({ id: "a", version: 3, reason: "Checked", ...more }),
    );
    await waitFor(() => expect(within(dialog).queryByLabelText("Reason")).toBeNull());
  });

  it("offers nothing more for a closed danger, and no filling for a type without a size", async () => {
    startWithDangers(
      [danger("a", { state: "Repaired" }), danger("b", { details: { type: "road_block", size: null } })],
      rights,
    );
    const user = await open("/map");
    const [closed, block] = await screen.findAllByRole("button", { name: /^Details of/ });
    await user.click(closed as Element);
    const dialog = await screen.findByRole("dialog");
    expect(await within(dialog).findByText("Repaired")).toBeVisible();
    expect(within(dialog).queryByRole("button", { name: "Change" })).toBeNull();
    await user.click(within(dialog).getByRole("button", { name: "Close" }));
    await user.click(block as Element);
    expect(await screen.findByRole("button", { name: "It is repaired" })).toBeVisible();
    expect(screen.queryByRole("button", { name: "It was filled" })).toBeNull();
  });
});
