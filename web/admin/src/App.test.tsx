import en from "@config/languages/en.json";
import { act, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import type { MenuPage } from "@/features/pages.tsx";
import { read } from "@/shared/session.ts";
import { startTexts, useTexts } from "@/shared/texts.ts";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";

const pages: MenuPage[] = [
  {
    path: "/one",
    group: "team",
    icon: "users",
    title: "dashboard.join",
    help: "dashboard.join_help",
    permission: "one.read",
    content: <p>first page</p>,
  },
  {
    path: "/two",
    group: "team",
    icon: "users",
    title: "dashboard.password",
    help: "dashboard.new_password_help",
    permission: "two.read",
    content: <p>second page</p>,
  },
];

const Sample = () => <p>{useTexts().write("dashboard.cancel")}</p>;

const signedOut = () => new Refusal(400, { code: "tokens.ended" });

describe("the menu", () => {
  it("shows only what the person may open", async () => {
    new FakeServer(["one.read"]);
    const user = await open("/", pages);

    const menu = await screen.findByRole("navigation", { name: "Menu" });
    await user.click(await within(menu).findByRole("link", { name: "Join the team" }));

    expect(screen.getByText("first page")).toBeVisible();
    expect(within(menu).queryByRole("link", { name: "Password" })).toBeNull();
    expect(screen.getByText("Amina")).toBeVisible();
  });

  it("leaves out a group without open pages, and closes after a choice on a small screen", async () => {
    new FakeServer(["one.read"]);
    const user = await open("/", pages);
    const menu = await screen.findByRole("navigation", { name: "Menu" });
    const button = screen.getByRole("button", { name: "Menu" });

    expect(await within(menu).findByRole("region", { name: "Team" })).toBeVisible();
    expect(within(menu).queryByRole("region", { name: "Road" })).toBeNull();

    await user.click(button);
    expect(button).toHaveAttribute("aria-expanded", "true");
    await user.click(within(menu).getByRole("link", { name: "Join the team" }));
    expect(button).toHaveAttribute("aria-expanded", "false");
  });

  it("explains when there are no permissions at all", async () => {
    new FakeServer();
    await open("/", pages);

    expect(await screen.findByText(/You have no roles yet/)).toBeVisible();
  });

  it("stops a direct link to a closed page", async () => {
    new FakeServer(["one.read"]);
    await open("/two", pages);

    expect(await screen.findByRole("heading", { name: "You can't open this page" })).toHaveFocus();
    expect(screen.queryByText("second page")).toBeNull();
  });

  it("explains an unknown address", async () => {
    new FakeServer(["one.read"]);
    await open("/nowhere", pages);

    expect(await screen.findByRole("heading", { name: "This page doesn't exist" })).toBeVisible();
  });
});

describe("signing in", () => {
  it("opens the page that was asked for", async () => {
    const server = new FakeServer(["one.read"]).on("POST /connect/token", signedOut);
    const user = await open("/one", pages);
    server.on("POST /connect/token", () => server.issue());

    await user.type(await screen.findByLabelText("Phone number"), "01700000001");
    await user.type(screen.getByLabelText("Password"), "a long password");
    await user.type(screen.getByLabelText("Authenticator code"), "123456{Enter}");

    expect(await screen.findByText("first page")).toBeVisible();
    expect(server.sent("POST /connect/token").at(-1)?.body).toEqual({
      grant_type: "staff",
      number: "01700000001",
      password: "a long password",
      code: "123456",
      keep: "cookie",
    });
  });

  it("shows a refusal and moves to it", async () => {
    new FakeServer().on("POST /connect/token", () => new Refusal(401, { code: "staff.wrong_sign_in" }));
    const user = await open("/", pages);

    await user.click(await screen.findByRole("button", { name: "Sign in" }));

    await waitFor(() => expect(screen.getByRole("alert")).toHaveFocus());
    expect(screen.queryByText("staff.wrong_sign_in")).toBeNull();
  });

  it("returns to the same page after an expired session", async () => {
    const server = new FakeServer(["one.read"]);
    await open("/one", pages);
    await screen.findByText("first page");
    server
      .on("GET /account", () => new Refusal(401, { code: "request.not_signed_in" }))
      .on("POST /connect/token", signedOut);

    await act(async () => {
      await read("/account").catch(() => undefined);
    });

    expect(await screen.findByText("You were signed out. Sign in to continue.")).toBeVisible();
    server
      .on("POST /connect/token", () => server.issue())
      .on("GET /account", () => ({ id: "me", name: "Amina" }));
    await userEvent.click(screen.getByRole("button", { name: "Sign in" }));
    expect(await screen.findByText("first page")).toBeVisible();
  });

  it("says so when signing out did not reach the server", async () => {
    const server = new FakeServer(["one.read"]).on("POST /sessions/sign-out", () => {
      throw new TypeError("offline");
    });
    const user = await open("/", pages);

    await user.click(await screen.findByRole("button", { name: "Sign out" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("There is no connection");
    server.on("POST /sessions/sign-out", () => undefined);
    await user.click(screen.getByRole("button", { name: "Sign out" }));
    expect(await screen.findByRole("button", { name: "Sign in" })).toBeVisible();
    expect(screen.queryByText("You were signed out. Sign in to continue.")).toBeNull();
  });
});

describe("the texts", () => {
  const bangla = { "dashboard.home": "হোম", "dashboard.sign_out": "বের হোন" };

  it("change with the language and are remembered", async () => {
    await startTexts({ en, bn: bangla });
    new FakeServer(["one.read"]);
    const user = await open("/", pages);

    await user.selectOptions(await screen.findByLabelText("Language"), "bn");

    expect(await screen.findByRole("heading", { name: "হোম" })).toBeVisible();
    expect(screen.getByRole("navigation", { name: "Menu" })).toBeVisible();
    expect(document.documentElement.lang).toBe("bn");
    expect(localStorage.getItem("language")).toBe("bn");
  });

  it("offer no choice when there is one language", async () => {
    new FakeServer(["one.read"]);
    await open("/", pages);

    await screen.findByText("Amina");
    expect(screen.queryByLabelText("Language")).toBeNull();
  });

  it("fall back to English for a missing text", async () => {
    localStorage.setItem("language", "bn");
    await startTexts({ en, bn: bangla });
    render(<Sample />);

    expect(screen.getByText("Cancel")).toBeVisible();
  });
});
