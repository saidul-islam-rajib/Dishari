import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";

const step = { name: "Amina", secret: "ABCD EFGH", address: "otpauth://totp/x?secret=ABCDEFGH" };

describe("joining", () => {
  it("goes from the set-up code to the spare codes", async () => {
    const server = new FakeServer()
      .on("POST /staff/first-owner", () => ({ token: "joining" }))
      .on("POST /staff/invitation", () => step)
      .on("POST /staff/join", () => ({ codes: ["1111-2222", "3333-4444"] }));
    const user = await open("/first-owner");

    await user.type(screen.getByLabelText("Set-up code"), "abc");
    await user.type(screen.getByLabelText("Name"), "Amina");
    await user.type(screen.getByLabelText("Phone number"), "01700000001");
    await user.click(screen.getByRole("button", { name: "Continue" }));

    expect(await screen.findByText("ABCD EFGH")).toBeVisible();
    expect(screen.getByRole("img", { name: "Picture code for your authenticator app" })).toBeVisible();
    await user.type(screen.getByLabelText("New password"), "a long password");
    await user.type(screen.getByLabelText("Code from the app"), "123456");
    await user.click(screen.getByRole("button", { name: "Join the team" }));

    expect(await screen.findByText("3333-4444")).toBeVisible();
    expect(server.sent("POST /staff/first-owner")[0]?.body).toEqual({
      setupCode: "abc",
      name: "Amina",
      number: "01700000001",
    });
    expect(server.sent("POST /staff/join")[0]?.body).toEqual({
      token: "joining",
      password: "a long password",
      code: "123456",
    });
  });

  it("explains an old invitation", async () => {
    new FakeServer().on("POST /staff/invitation", () => new Refusal(404, { code: "request.unknown" }));
    await open("/join#old");

    expect(await screen.findByRole("alert")).toBeVisible();
    expect(screen.queryByLabelText("New password")).toBeNull();
  });

  it("shows a problem beside its field", async () => {
    new FakeServer()
      .on("POST /staff/invitation", () => step)
      .on("POST /staff/join", () => new Refusal(400, { code: "request.required", field: "password" }));
    const user = await open("/join#token");

    await user.click(await screen.findByRole("button", { name: "Join the team" }));

    const password = await screen.findByLabelText("New password");
    expect(password).toBeInvalid();
    expect(password).toHaveFocus();
    expect(password).toHaveAccessibleDescription(/At least 12 characters/);
    expect(screen.queryByRole("alert")).toBeNull();
  });
});
