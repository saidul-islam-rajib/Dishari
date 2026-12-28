import { expect, test } from "@playwright/test";
import { expectAccessible, join, type Person, signIn } from "./people.ts";

test.describe.configure({ mode: "serial" });

let owner: Person;

test("the first owner joins and signs in", async ({ page }) => {
  await page.goto("/first-owner");
  await expectAccessible(page);
  await page.getByLabel("Set-up code").fill(process.env.OWNER_SETUP_CODE ?? "");
  await page.getByLabel("Name").fill("First Owner");
  await page.getByLabel("Phone number").fill("01700000001");
  await page.getByRole("button", { name: "Continue" }).click();
  await expect(page.getByRole("heading", { name: "Join the team" })).toBeVisible();
  await expectAccessible(page);
  owner = await join(page, { number: "01700000001", password: "three quiet green rivers" });
  await page.getByRole("link", { name: "Sign in" }).click();
  await expectAccessible(page);
  await signIn(page, owner);

  await expect(page.getByText("First Owner")).toBeVisible();
  await expectAccessible(page);
});

test("a reload keeps the session, and signing out ends it", async ({ page, context }) => {
  await page.goto("/");
  await signIn(page, owner);
  await expect(page.getByText("First Owner")).toBeVisible();

  await page.reload();
  await expect(page.getByText("First Owner")).toBeVisible();
  const kept = (await context.cookies()).filter((cookie) => cookie.name === "__Host-refresh");
  expect(kept).toHaveLength(1);
  expect(kept[0]).toMatchObject({ httpOnly: true, secure: true, sameSite: "Strict" });
  expect(await page.evaluate(() => JSON.stringify({ ...localStorage, ...sessionStorage }))).not.toContain(
    "ey",
  );

  await page.getByRole("button", { name: "Sign out" }).click();
  await expect(page.getByRole("button", { name: "Sign in" })).toBeVisible();
  await page.reload();
  await expect(page.getByRole("button", { name: "Sign in" })).toBeVisible();
});
