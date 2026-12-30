import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { startWithDangers } from "@/testing/dangers.ts";
import { open } from "@/testing/server.tsx";
import type { Correction } from "./corrections.ts";

const hole: Correction = {
  id: "c1",
  thing: "Danger",
  name: null,
  before: { name: "pothole", place: { latitude: 23.8, longitude: 90.4 }, direction: 90 },
  latitude: 23.8005,
  longitude: 90.4,
  metres: 55.6,
  otherSide: true,
  note: "It is by the gate.",
  sentAt: "2027-01-01T04:00:00Z",
};

const renamed: Correction = {
  ...hole,
  id: "c2",
  thing: "Landmark",
  name: "Invented Gate",
  before: { name: "Invented Tower", place: { latitude: 23.8, longitude: 90.4 }, direction: null },
  otherSide: false,
  note: null,
};

const missing: Correction = {
  ...renamed,
  id: "c3",
  thing: "NewLandmark",
  name: "Invented Market",
  before: null,
  metres: null,
};

const gone: Correction = { ...hole, id: "c4", before: null, metres: null };

const start = (list: Correction[]) => {
  const server = startWithDangers([], ["corrections.decide"]);
  return server
    .on("GET /admin/corrections", () => list)
    .on("GET /danger-types", () => [{ key: "pothole", texts: { en: { name: "Pothole" } } }])
    .on("POST /admin/corrections/decide", () => undefined);
};

const openCard = async (name: string) => {
  const user = await open("/corrections");
  const card = within(await screen.findByRole("article", { name }));
  await user.click(card.getByRole("button", { name: "Open" }));
  return { user, card, dialog: within(await screen.findByRole("dialog", { name })) };
};

describe("corrected places", () => {
  it("can be none", async () => {
    start([]);
    await open("/corrections");

    expect(await screen.findByText("Nobody has corrected a place.")).toBeVisible();
  });

  it("show the old and the new place, and are approved with a reason", async () => {
    const server = start([hole]);
    const { user, card, dialog } = await openCard("Pothole is in the wrong place");

    expect(card.getByText("Moved 56 metres")).toBeVisible();
    expect(card.getByText("Other side of the road")).toBeVisible();
    expect(dialog.getByText("It is by the gate.")).toBeVisible();
    expect(dialog.getByText("56 metres")).toBeVisible();
    expect(await dialog.findByText("Old place")).toBeInTheDocument();
    expect(dialog.getByText("New place")).toBeInTheDocument();

    await user.click(dialog.getByRole("button", { name: "It is right" }));
    const question = within(screen.getByRole("dialog", { name: "It is right" }));
    await user.type(question.getByLabelText("Reason"), "Seen");
    await user.click(question.getByRole("button", { name: "It is right" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/corrections/decide")[0]?.body).toEqual({
      id: "c1",
      isRight: true,
      reason: "Seen",
    });
  });

  it("show a new name", async () => {
    start([renamed]);
    const { dialog } = await openCard("Invented Tower is in the wrong place");

    expect(dialog.getByText("Invented Gate")).toBeVisible();
    expect(dialog.queryByText("Direction until now")).toBeNull();
  });

  it("can be a place that is missing", async () => {
    start([missing]);
    const { dialog } = await openCard("Invented Market is missing on the map");

    expect(dialog.getByRole("button", { name: "It is right" })).toBeEnabled();
    expect(dialog.queryByText("Known as")).toBeNull();
  });

  it("can only be refused when the old place is gone", async () => {
    const server = start([gone]);
    const { user, dialog } = await openCard("A place that is no longer on the map");

    expect(dialog.queryByRole("button", { name: "It is right" })).toBeNull();
    await user.click(dialog.getByRole("button", { name: "It is wrong" }));
    const question = within(screen.getByRole("dialog", { name: "It is wrong" }));
    await user.type(question.getByLabelText("Reason"), "Repaired");
    await user.click(question.getByRole("button", { name: "It is wrong" }));

    await waitFor(() =>
      expect(server.sent("POST /admin/corrections/decide")[0]?.body).toEqual({
        id: "c4",
        isRight: false,
        reason: "Repaired",
      }),
    );
  });
});
