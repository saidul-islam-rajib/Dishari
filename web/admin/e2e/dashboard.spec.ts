import { expect, type Page, test } from "@playwright/test";
import { expectAccessible, join, type Person, signIn } from "./people.ts";

test.describe.configure({ mode: "serial" });

let owner: Person;
let page: Page;

test.beforeAll(async ({ browser }) => {
  page = await (await browser.newContext()).newPage();
});

test.afterAll(() => page.context().close());

test("the first owner joins and signs in", async () => {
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

test("a role is added, given and limits what a new person sees", async ({ browser }) => {
  await page.getByRole("navigation").getByRole("link", { name: "Roles" }).click();
  await page.getByRole("button", { name: "New role" }).click();
  await page.getByLabel("Name").fill("Reader");
  await page.getByLabel("See settings").check();
  await page.getByLabel("Reason").fill("Reads settings");
  await expectAccessible(page);
  await page.getByRole("button", { name: "Save" }).click();
  await expect(page.getByRole("cell", { name: "Reader", exact: true })).toBeVisible();

  await page.getByRole("link", { name: "Team" }).click();
  await page.getByRole("button", { name: "Invite a person" }).click();
  await page.getByLabel("Name").fill("Second Person");
  await page.getByLabel("Phone number").fill("01700000002");
  await page.getByLabel("Reason").fill("Joins");
  await page.getByRole("dialog").getByRole("button", { name: "Invite a person" }).click();
  const link = await page.getByRole("dialog").locator("code").textContent();
  await page.getByRole("button", { name: "Close" }).click();

  const other = await (await browser.newContext()).newPage();
  await other.goto(link ?? "");
  const reader = await join(other, { number: "01700000002", password: "four loud yellow trains" });

  await page.reload();
  await page.getByRole("button", { name: "Roles of Second Person" }).click();
  await page.getByLabel("Reader").check();
  await page.getByLabel("Reason").fill("Reads settings");
  await page.getByRole("button", { name: "Save" }).click();
  await expect(page.getByRole("dialog")).toBeHidden();
  await expectAccessible(page);

  await other.goto("/staff");
  await signIn(other, reader);
  await expect(other.getByRole("heading", { name: "You can't open this page" })).toBeVisible();
  await expect(other.getByRole("link", { name: "Team" })).toHaveCount(0);

  await page.getByRole("button", { name: "Block Second Person" }).click();
  await page.getByLabel("Reason").fill("Test is over");
  await page.getByRole("dialog").getByRole("button", { name: "Block" }).click();
  await expect(page.getByRole("cell", { name: "Blocked", exact: true })).toBeVisible();
  await other.reload();
  await expect(other.getByRole("button", { name: "Sign in", exact: true })).toBeVisible();
});

test("a setting is changed and undone", async () => {
  await page.getByRole("navigation").getByRole("link", { name: "Settings" }).click();
  await page.getByLabel("Search").fill("codes.digits");
  const card = page.getByRole("article", { name: "Digits in a code" });
  await card.getByRole("button", { name: "Change" }).click();
  await page.getByLabel("Value").fill("9");
  await page.getByLabel("Reason").fill("Harder to guess");
  await page.getByRole("button", { name: "Save" }).click();
  await expect(page.getByText("Enter 8 or less.")).toBeVisible();
  await expectAccessible(page);
  await page.getByLabel("Value").fill("8");
  await page.getByRole("button", { name: "Save" }).click();
  await expect(card.getByText("8", { exact: true })).toBeVisible();

  await card.getByRole("button", { name: "History" }).click();
  await expect(page.getByRole("cell", { name: "First Owner" })).toBeVisible();
  await page.getByRole("button", { name: "Undo change 2" }).click();
  await page.getByLabel("Reason").fill("Too long to type");
  await page.getByRole("button", { name: "Undo", exact: true }).click();
  await expect(page.getByText("(undid change 2)")).toBeVisible();
  await expectAccessible(page);
  await page.getByRole("button", { name: "Close" }).click();
  await expect(card.getByText("6", { exact: true })).toBeVisible();
});

test("a reload keeps the session, and signing out ends it", async () => {
  await page.reload();
  await expect(page.getByText("First Owner")).toBeVisible();
  const kept = (await page.context().cookies()).filter((cookie) => cookie.name === "__Host-refresh");
  expect(kept).toHaveLength(1);
  expect(kept[0]).toMatchObject({ httpOnly: true, secure: true, sameSite: "Strict" });
  expect(await page.evaluate(() => JSON.stringify({ ...localStorage, ...sessionStorage }))).not.toContain(
    "ey",
  );

  await page.getByRole("button", { name: "Sign out" }).click();
  await expect(page.getByRole("button", { name: "Sign in", exact: true })).toBeVisible();
  await page.reload();
  await expect(page.getByRole("button", { name: "Sign in", exact: true })).toBeVisible();
});
