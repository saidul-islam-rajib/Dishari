import { screen, waitFor } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FakeServer, open } from "@/testing/server.tsx";

describe("requests that wait", () => {
  it("to become a rider are approved with a reason", async () => {
    let items = [
      { id: "m1", accountName: "Karim", type: "rider", askedAt: "2027-01-01T00:00:00Z" },
      { id: "m2", accountName: null, type: "driver", askedAt: "2027-01-01T00:00:00Z" },
    ];
    const server = new FakeServer(["memberships.decide"])
      .on("GET /admin/memberships", () => ({ items, hasMore: false }))
      .on("POST /admin/memberships/decide", () => {
        items = [];
      });
    const user = await open("/memberships");

    expect(await screen.findByRole("button", { name: "Approve driver" })).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Approve Karim" }));
    await user.type(screen.getByLabelText("Reason"), "Papers are right");
    await user.click(screen.getByRole("button", { name: "Approve" }));

    expect(await screen.findByText("Nothing is waiting for you.")).toBeVisible();
    expect(server.sent("POST /admin/memberships/decide")[0]?.body).toEqual({
      membershipId: "m1",
      approve: true,
      reason: "Papers are right",
    });
  });

  it("to move an account show both names and can be refused", async () => {
    const request = {
      givenName: "Karim",
      oldNumber: "+8801700000001",
      newNumber: "+8801700000002",
      note: null,
      requestedAt: "2027-01-01T00:00:00Z",
      decidableFrom: "2027-01-02T00:00:00Z",
    };
    const server = new FakeServer(["accounts.recover"])
      .on("GET /admin/recoveries", () => ({
        items: [
          { ...request, id: "a", accountName: "Karim Ahmed", objectedAt: "2027-01-01T10:00:00Z" },
          { ...request, id: "b", givenName: "Rahim", accountName: null, objectedAt: null },
        ],
        hasMore: false,
      }))
      .on("POST /admin/recoveries/decide", () => undefined);
    const user = await open("/recoveries");

    expect(await screen.findByText("Karim Ahmed")).toBeVisible();
    expect(screen.getByText("No account with this number")).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Refuse Karim" }));
    await user.click(screen.getByRole("button", { name: "Refuse" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/recoveries/decide")[0]?.body).toMatchObject({
      recoveryId: "a",
      approve: false,
    });
  });
});
