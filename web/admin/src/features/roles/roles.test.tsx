import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { Role } from "./roles.ts";

const long = "ক".repeat(60);
const reviewer: Role = {
  id: "r1",
  name: "Reviewer",
  permissions: ["settings.view"],
  isOwner: false,
  people: 3,
  version: 4,
};
const owner: Role = { id: "o", name: long, permissions: [], isOwner: true, people: 1, version: 1 };

const start = (roles: Role[], permissions = ["roles.view", "roles.change"]) =>
  new FakeServer(permissions).on("GET /admin/roles", () => ({
    roles,
    permissions: ["settings.view", "settings.change", "brand.new"],
  }));

describe("roles", () => {
  it("can be empty", async () => {
    start([]);
    await open("/roles");

    expect(await screen.findByText("There are no roles yet.")).toBeVisible();
  });

  it("show the owner role without a way to change it", async () => {
    start([owner]);
    await open("/roles");

    expect(await screen.findByText(long)).toBeVisible();
    expect(screen.getByText("Everything")).toBeVisible();
    expect(screen.queryByRole("button", { name: `Change ${long}` })).toBeNull();
  });

  it("are read only without the permission", async () => {
    start([reviewer], ["roles.view"]);
    await open("/roles");

    expect(await screen.findByText("Reviewer")).toBeVisible();
    expect(screen.queryByRole("button", { name: "New role" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Change Reviewer" })).toBeNull();
  });

  it("are created with chosen permissions", async () => {
    const server = start([]).on("POST /admin/roles", () => reviewer);
    const user = await open("/roles");

    await user.click(await screen.findByRole("button", { name: "New role" }));
    await user.type(screen.getByLabelText("Name"), "Reviewer");
    await user.click(screen.getByLabelText("See settings"));
    await user.click(screen.getByLabelText("brand.new"));
    await user.type(screen.getByLabelText("Reason"), "Needed");
    await user.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/roles")[0]?.body).toEqual({
      name: "Reviewer",
      permissions: ["settings.view", "brand.new"],
      reason: "Needed",
    });
  });

  it("changed by two people at once keep the first change and the second person's text", async () => {
    let current = reviewer;
    const server = start([reviewer])
      .on("GET /admin/roles", () => ({ roles: [current], permissions: ["settings.view"] }))
      .on("PUT /admin/roles", ({ body }) =>
        (body as Role).version === current.version
          ? current
          : new Refusal(409, { code: "request.changed_meanwhile" }),
      );
    const user = await open("/roles");
    await user.click(await screen.findByRole("button", { name: "Change Reviewer" }));
    current = { ...reviewer, name: "Checker", version: 5 };

    await user.type(screen.getByLabelText("Name"), " two");
    await user.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Someone else changed this");
    expect(screen.getByLabelText("Name")).toHaveValue("Reviewer two");
    await user.click(screen.getByRole("button", { name: "Cancel" }));
    await user.click(await screen.findByRole("button", { name: "Change Checker" }));
    await user.click(screen.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("PUT /admin/roles").at(-1)?.body).toMatchObject({ version: 5, name: "Checker" });
  });

  it("show a problem beside the permissions", async () => {
    start([]).on(
      "POST /admin/roles",
      () => new Refusal(400, { code: "roles.unknown_permission", field: "permissions" }),
    );
    const user = await open("/roles");
    await user.click(await screen.findByRole("button", { name: "New role" }));
    await user.click(screen.getByRole("button", { name: "Save" }));

    const group = await screen.findByRole("group", { name: "Permissions" });
    expect(within(group).getByText("Choose permissions from the list.")).toBeVisible();
  });

  it("are deleted together with their access only when that is chosen", async () => {
    const server = start([reviewer]).on("POST /admin/roles/delete", () => undefined);
    const user = await open("/roles");
    await user.click(await screen.findByRole("button", { name: "Delete Reviewer" }));
    await user.click(screen.getByLabelText("Remove it from them too"));
    await user.click(screen.getByRole("button", { name: "Delete" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/roles/delete")[0]?.body).toEqual({
      roleId: "r1",
      removeFromPeople: true,
      reason: "",
    });
  });
});
