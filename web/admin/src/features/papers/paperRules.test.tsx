import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { PaperRules } from "./paperRules.ts";

const kind = (key: string, name: string) => ({
  key,
  hasLastDay: false,
  texts: { en: { name, help: "" } },
});

const rules: PaperRules = {
  papers: [
    kind("face", "Photo of your face"),
    kind("tax_token", "Tax token"),
    kind("fitness", "Fitness certificate"),
  ],
  vehicles: [
    {
      needs: {
        vehicle: "Motorbike",
        seats: 1,
        isOffered: true,
        papers: [
          { paper: "face", from: null },
          { paper: "tax_token", from: "2027-03-01" },
        ],
      },
      version: 3,
    },
    { needs: { vehicle: "Truck", seats: 2, isOffered: false, papers: [] }, version: 0 },
  ],
};

const start = (permissions = ["paper_rules.view", "paper_rules.change"]) =>
  new FakeServer(permissions).on("GET /admin/paper-rules", () => rules);

const findCard = async (name: string) => within(await screen.findByRole("region", { name }));

describe("needed papers", () => {
  it("are listed for every vehicle, known or not, with their first day", async () => {
    start(["paper_rules.view"]);
    await open("/paper-rules");
    const bike = await findCard("Motorbike");
    expect(bike.getByText("Photo of your face")).toBeVisible();
    expect(bike.getByText("Needed from 1 March 2027")).toBeVisible();
    expect(bike.getByText("New riders can choose it")).toBeVisible();
    expect((await findCard("Truck")).getByText("Not for new riders")).toBeVisible();
    expect(screen.queryByRole("button", { name: /^Change/ })).toBeNull();
  });

  it("change with a first day and a reason, in the order of the list", async () => {
    const server = start().on("POST /admin/paper-rules", () => rules.vehicles[0]);
    const user = await open("/paper-rules");
    await user.click(await screen.findByRole("button", { name: /^Change.*Motorbike/ }));
    const dialog = within(await screen.findByRole("dialog"));
    await user.click(dialog.getByLabelText("Photo of your face"));
    await user.click(dialog.getByLabelText("Fitness certificate"));
    await user.type(dialog.getByLabelText(/^Fitness certificate: needed from/), "2027-06-01");
    await user.clear(dialog.getByLabelText(/^Tax token: needed from/));
    await user.click(dialog.getByLabelText("Photo of your face"));
    await user.click(dialog.getByLabelText("New riders can choose it"));
    await user.clear(dialog.getByLabelText("Seats for customers"));
    await user.type(dialog.getByLabelText("Seats for customers"), "2");
    await user.type(dialog.getByLabelText("Reason"), "New rule");
    await user.click(dialog.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/paper-rules")[0]?.body).toEqual({
      vehicle: "Motorbike",
      seats: 2,
      isOffered: false,
      papers: [
        { paper: "face", from: null },
        { paper: "tax_token", from: null },
        { paper: "fitness", from: "2027-06-01" },
      ],
      version: 3,
      reason: "New rule",
    });
  });

  it("stay open with an explanation when a change is refused", async () => {
    start().on(
      "POST /admin/paper-rules",
      () => new Refusal(422, { code: "request.out_of_range", field: "seats" }),
    );
    const user = await open("/paper-rules");
    await user.click(await screen.findByRole("button", { name: /^Change.*Truck/ }));
    const dialog = within(await screen.findByRole("dialog"));
    await user.click(dialog.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(dialog.getByLabelText("Seats for customers")).toBeInvalid());
  });
});
