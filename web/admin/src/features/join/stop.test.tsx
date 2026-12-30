import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";

const button = { name: "Don't be my emergency contact" };

describe("saying no as an emergency contact", () => {
  it("waits for the button, then sends the key of the link without signing in", async () => {
    const server = new FakeServer().on("POST /contacts/stop", () => ({}));
    const user = await open("/stop-contact#secret");

    const press = await screen.findByRole("button", button);
    expect(server.sent("POST /contacts/stop")).toHaveLength(0);
    await user.click(press);

    expect(await screen.findByText(/can't reach you as emergency contact/)).toBeVisible();
    expect(server.sent("POST /contacts/stop")[0]?.body).toEqual({ key: "secret" });
    expect(screen.queryByRole("button", button)).toBeNull();
  });

  it("explains an unknown link", async () => {
    new FakeServer().on("POST /contacts/stop", () => new Refusal(404, { code: "contacts.unknown" }));
    const user = await open("/stop-contact");
    await user.click(await screen.findByRole("button", button));

    expect(await screen.findByRole("alert")).toHaveTextContent("doesn't exist any more");
    expect(screen.getByRole("button", button)).toBeVisible();
  });
});
