import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { CompanyService } from "./services.ts";

const licence = { number: "RS-12", givenBy: "BRTA", firstDay: "2026-07-01", lastDay: "2027-06-30" };

const service = (name: string, more: Partial<CompanyService> = {}): CompanyService => ({
  service: name.toLowerCase(),
  texts: { en: { name, help: `About ${name}` } },
  licence: null,
  isOn: false,
  isOpen: false,
  version: 0,
  ...more,
});

const start = (permissions = ["services.view", "services.change"]) =>
  new FakeServer(permissions).on("GET /admin/services", () => [
    service("Rides", { licence, isOn: true, isOpen: true, version: 4 }),
    service("Courier"),
    service("Shop", { licence, isOn: true }),
    service("New", { texts: {} }),
  ]);

const findService = async (name: string) => within(await screen.findByRole("article", { name }));

async function change(name: string) {
  const user = await open("/services");
  await user.click(await screen.findByRole("button", { name: `Change ${name}` }));
  return { user, dialog: within(await screen.findByRole("dialog")) };
}

describe("services and licences", () => {
  it("show which services are open and why the others are not", async () => {
    start(["services.view"]);
    await open("/services");
    const rides = await findService("Rides");
    expect(rides.getByText("Open for customers")).toBeVisible();
    expect(rides.getByText("Licence RS-12 from BRTA, valid 1 July 2026 to 30 June 2027")).toBeVisible();
    expect((await findService("Courier")).getByText("No licence saved")).toBeVisible();
    expect((await findService("Shop")).getByText("Closed, no valid licence")).toBeVisible();
    expect(await findService("new")).toBeTruthy();
    expect(screen.queryByRole("button", { name: /^Change/ })).toBeNull();
  });

  it("save a licence and switch a service on", async () => {
    const server = start().on("POST /admin/services", () => service("Courier"));
    const { user, dialog } = await change("Courier");
    await user.click(dialog.getByLabelText("Switched on"));
    await user.type(dialog.getByLabelText("Licence number"), "RS-12");
    await user.type(dialog.getByLabelText("Given by"), "BRTA");
    await user.type(dialog.getByLabelText("First day"), "2026-07-01");
    await user.type(dialog.getByLabelText("Last day"), "2027-06-30");
    await user.type(dialog.getByLabelText("Reason"), "Licence came");
    await user.click(dialog.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/services")[0]?.body).toEqual({
      service: "courier",
      licence,
      isOn: true,
      version: 0,
      reason: "Licence came",
    });
  });

  it("take a licence away when every field is empty", async () => {
    const server = start().on("POST /admin/services", () => service("Rides"));
    const { user, dialog } = await change("Rides");
    await user.click(dialog.getByLabelText("Switched on"));

    for (const field of ["Licence number", "Given by", "First day", "Last day"]) {
      await user.clear(dialog.getByLabelText(field));
    }

    await user.click(dialog.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/services")[0]?.body).toMatchObject({ licence: null, isOn: false });
  });

  it("send half a licence as it is, and explain the refusals", async () => {
    const server = start().on(
      "POST /admin/services",
      () =>
        new Refusal(
          422,
          { code: "services.licence_needed" },
          { code: "request.required", field: "licence.lastDay" },
        ),
    );
    const { user, dialog } = await change("Courier");
    await user.type(dialog.getByLabelText("Licence number"), "RS-12");
    await user.click(dialog.getByRole("button", { name: "Save" }));

    expect(await dialog.findByText(/Save a licence that is valid today first/)).toBeVisible();
    expect(dialog.getByLabelText("Last day")).toBeInvalid();
    expect(server.sent("POST /admin/services")[0]?.body).toMatchObject({
      licence: { number: "RS-12", givenBy: "" },
    });
  });
});
