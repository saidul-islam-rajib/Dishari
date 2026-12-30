import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { startWithDangers } from "@/testing/dangers.ts";
import { open } from "@/testing/server.tsx";
import type { Landmark } from "./landmarks.ts";

const tower: Landmark = { id: "a", name: "Invented Tower", latitude: 23.8, longitude: 90.4, version: 2 };

const start = (list: Landmark[], permissions = ["dangers.view", "roads.change"]) =>
  startWithDangers([], permissions)
    .on("GET /admin/landmarks", () => list)
    .on("PUT /admin/landmarks", () => tower)
    .on("POST /admin/landmarks/remove", () => undefined);

const findMap = async () => {
  const picture = await screen.findByRole("img", { name: /Test map/ });
  vi.spyOn(picture, "getBoundingClientRect").mockReturnValue(new DOMRect(0, 0, 400, 400));
  return picture;
};

describe("landmarks", () => {
  it("can be empty and read only", async () => {
    start([], ["dangers.view"]);
    await open("/landmarks");

    expect(await screen.findByText("There are no landmarks yet.")).toBeVisible();
    expect(screen.queryByRole("button", { name: "New landmark" })).toBeNull();
  });

  it("are written by hand, and an empty position is sent as nothing", async () => {
    const server = start([]);
    const user = await open("/landmarks");
    await user.click(await screen.findByRole("button", { name: "New landmark" }));
    await user.type(screen.getByLabelText("Name"), "New Tower");
    await user.type(screen.getByLabelText("Latitude"), "23.81");
    await user.type(screen.getByLabelText("Reason"), "New");
    await user.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("PUT /admin/landmarks")[0]?.body).toEqual({
      id: expect.any(String),
      name: "New Tower",
      latitude: 23.81,
      longitude: null,
      version: 0,
      reason: "New",
    });
  });

  it("start at the place that was pressed on the map", async () => {
    start([]);
    await open("/landmarks");
    fireEvent.click(await findMap(), { clientX: 10, clientY: 10 });

    const dialog = within(await screen.findByRole("dialog"));
    expect((dialog.getByLabelText("Latitude") as HTMLInputElement).value).toMatch(/^2\d\.\d+$/);
  });

  it("are changed and removed", async () => {
    const server = start([tower]);
    const user = await open("/landmarks");
    await user.click(await screen.findByRole("button", { name: "Change Invented Tower" }));
    expect(screen.getByLabelText("Latitude")).toHaveValue(23.8);
    await user.type(screen.getByLabelText("Reason"), "Same");
    await user.click(screen.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("PUT /admin/landmarks")[0]?.body).toMatchObject({
      id: "a",
      version: 2,
      latitude: 23.8,
    });

    await user.click(screen.getByRole("button", { name: "Remove Invented Tower" }));
    const dialog = within(screen.getByRole("dialog"));
    await user.type(dialog.getByLabelText("Reason"), "Gone");
    await user.click(dialog.getByRole("button", { name: "Remove" }));
    await waitFor(() =>
      expect(server.sent("POST /admin/landmarks/remove")[0]?.body).toEqual({
        id: "a",
        version: 2,
        reason: "Gone",
      }),
    );
  });
});
