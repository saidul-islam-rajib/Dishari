import { expect, type Page, test } from "@playwright/test";
import { expectAccessible, join, type Person, signIn } from "./people.ts";
import { askWay, firstCheck, type Rider, sendPicture, sendReport, signUpRider } from "./riders.ts";

test.describe.configure({ mode: "serial" });

let owner: Person;
let page: Page;
let rider: Rider;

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
  await page.getByRole("button", { name: "Save", exact: true }).click();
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
  await page.getByRole("button", { name: "Save", exact: true }).click();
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
  await page.getByRole("button", { name: "Save", exact: true }).click();
  await expect(page.getByText("Enter 8 or less.")).toBeVisible();
  await expectAccessible(page);
  await page.getByLabel("Value").fill("8");
  await page.getByRole("button", { name: "Save", exact: true }).click();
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

test("the next sign-up uses the way that was moved first", async ({ request }) => {
  let numbers = 0;
  const nextNumber = () => `+88018${String(++numbers).padStart(8, "0")}`;
  expect(await askWay(request, nextNumber())).toBe("WhatsApp");
  await page.getByRole("navigation").getByRole("link", { name: "Sign-up and codes" }).click();
  await expectAccessible(page);
  const sms = page.getByRole("article", { name: "SMS" });
  const dialog = page.getByRole("dialog");

  await sms.getByRole("button", { name: "Move up: SMS" }).click();
  await dialog.getByLabel("Reason").fill("WhatsApp is slow today");
  await expectAccessible(page);
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(sms).toContainText("Used first");
  await expect(async () => expect(await askWay(request, nextNumber())).toBe("Sms")).toPass({
    timeout: 30_000,
  });

  await page.getByRole("button", { name: "Switch off: WhatsApp" }).click();
  await dialog.getByLabel("Reason").fill("Not needed");
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(dialog).toBeHidden();
  await sms.getByRole("button", { name: "Switch off: SMS" }).click();
  await dialog.getByLabel("Reason").fill("Not needed");
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(dialog.getByText(/must stay on/)).toBeVisible();
  await expectAccessible(page);
  await dialog.getByRole("button", { name: "Cancel" }).click();
  await expect(dialog).toBeHidden();
});

test("the map follows the setting without new code", async () => {
  await page.getByRole("navigation").getByRole("link", { name: "Hole map" }).click();
  await expect(page.getByText(/Google Maps has no key yet/)).toBeVisible();
  await expect(page.getByRole("img", { name: /Test map/ })).toBeVisible();

  await page.getByRole("navigation").getByRole("link", { name: "Settings" }).click();
  await page.getByRole("button", { name: "Change Map company" }).click();
  await page.getByLabel("Value").selectOption("test");
  await page.getByLabel("Reason").fill("No key yet");
  await page.getByRole("button", { name: "Save", exact: true }).click();
  await expect(page.getByRole("dialog")).toBeHidden();
  await page.goto("/map");
  await expect(page.getByRole("img", { name: /Test map/ })).toBeVisible();
  await expect(page.getByRole("alert")).toHaveCount(0);
});

test("a hole is put on the map, moved, undone and split", async () => {
  await page.goto("/map");
  const map = page.getByRole("img", { name: /Test map/ });
  const list = page.getByRole("region", { name: "Holes and other dangers" });
  await expect(page.getByText("Nothing found.")).toBeVisible();
  await page.getByRole("button", { name: "Add a danger" }).click();
  await map.click();
  await page.getByLabel("Direction of travel").fill("90");
  await page.getByLabel("Depth in centimetres").fill("9");
  await page.getByLabel("Reason").fill("Seen today");
  await expectAccessible(page);
  await page.getByRole("button", { name: "Save", exact: true }).click();
  await expect(list.getByRole("cell", { name: "Warns riders" })).toBeVisible();
  await expect(map.locator(".points .loud")).toHaveCount(1);

  await map.locator(".points .loud").click();
  const dialog = page.getByRole("dialog");
  await expectAccessible(page);
  await dialog.getByRole("button", { name: "Change" }).click();
  await page.getByLabel("Depth in centimetres").fill("2");
  await page.getByLabel("Reason").fill("Measured");
  await page.getByRole("button", { name: "Save", exact: true }).click();
  await expect(list.getByRole("cell", { name: "Doesn't warn" })).toBeVisible();

  await list.getByRole("button", { name: /^Details of/ }).click();
  await dialog.getByRole("button", { name: "History" }).click();
  await expect(dialog.getByRole("listitem")).toHaveText(["Depth in centimetres 2"]);
  await dialog.getByRole("button", { name: "Undo the last change" }).click();
  await dialog.getByLabel("Reason").fill("Wrong hole");
  await expectAccessible(page);
  await dialog.getByRole("button", { name: "Undo", exact: true }).click();
  await expect(dialog.getByText("Undid the change before")).toBeVisible();
  await dialog.getByRole("button", { name: "Close" }).click();
  await expect(list.getByRole("cell", { name: "Warns riders" })).toBeVisible();

  await list.getByRole("button", { name: /^Details of/ }).click();
  await dialog.getByRole("button", { name: "Split" }).click();
  const shown = await map.boundingBox();
  await map.click({ position: { x: (shown?.width ?? 0) / 2 + 40, y: (shown?.height ?? 0) / 2 } });
  await page.getByLabel("Reason").fill("Two holes");
  await expectAccessible(page);
  await page.getByRole("button", { name: "Split" }).click();
  await expect(page.getByText("2 on the map")).toBeVisible();
});

test("a rider's report is approved and then warns riders", async ({ request }) => {
  test.setTimeout(2 * firstCheck.timeout);
  rider = await signUpRider(request, "+8801700000003", "Rafi");
  const picture = await sendPicture(request, rider, "../../tests/pictures/road.jpg");
  await sendReport(request, rider, {
    type: "pothole",
    place: { latitude: 23.79, longitude: 90.41 },
    accuracyMetres: 5,
    direction: 90,
    note: "Behind the bus stop",
    seenAt: new Date().toISOString(),
    files: [picture],
  });

  await page.getByRole("navigation").getByRole("link", { name: "Check reports" }).click();
  await page.getByRole("button", { name: "Take the next report" }).click();
  await expect(page.getByText("Behind the bus stop")).toBeVisible();
  const shown = page.getByRole("img", { name: "Picture 1" });
  await expect(shown).toBeVisible();
  expect(
    await shown.evaluate((image: HTMLImageElement) => image.decode().then(() => image.naturalWidth)),
  ).toBeGreaterThan(0);
  await expectAccessible(page);
  await page.getByLabel("Depth in centimetres").fill("9");
  await page.getByRole("button", { name: "Approve and warn riders" }).press("Enter");
  await expect(page.getByText(/^Approved: Pothole/)).toBeVisible();
  await expect(page.getByRole("heading", { name: /No report is waiting/ })).toBeFocused();
  await expectAccessible(page);

  await expect(async () => {
    await page.goto("/map");
    await expect(page.getByText("3 on the map")).toBeVisible({ timeout: 3_000 });
  }).toPass();
});

test("a rider is blocked for misuse, and their live danger is looked at again", async ({ request }) => {
  await sendReport(request, rider, {
    type: "pothole",
    place: { latitude: 23.77, longitude: 90.42 },
    accuracyMetres: 5,
    direction: 90,
    note: "Nothing is there",
    seenAt: new Date().toISOString(),
    files: [],
  });

  await page.getByRole("navigation").getByRole("link", { name: "Check reports" }).click();
  await page.getByRole("button", { name: "Take the next report" }).click();
  await expect(page.getByText("Nothing is there")).toBeVisible();
  await page.getByRole("button", { name: "Show who reported it" }).click();
  await page
    .getByRole("main")
    .getByRole("link", { name: /^Rider / })
    .click();
  await expect(page.getByRole("region", { name: "Reports" })).toContainText("Nothing is there");
  await expectAccessible(page);

  await page.getByRole("button", { name: "Take a step" }).click();
  const dialog = page.getByRole("dialog");
  await dialog.getByLabel("Step").selectOption("Suspension");
  await dialog.getByLabel("Hours").fill("1");
  await dialog.getByLabel("Reason").fill("False holes");
  await dialog.getByRole("button", { name: "Take a step" }).click();
  await expect(dialog.getByText(/An earlier step comes first/)).toBeVisible();
  await expectAccessible(page);
  await dialog.getByLabel("Step").selectOption("Block");
  await dialog.getByLabel("Very serious misuse").check();
  await dialog.getByRole("button", { name: "Take a step" }).click();
  await expect(page.getByRole("region", { name: "Steps against misuse" })).toContainText("In force");
  await page.getByRole("link", { name: "All riders" }).click();
  await expect(page.getByRole("region", { name: "Riders to look at" })).toContainText("Block");
  await expectAccessible(page);

  await page.getByRole("navigation").getByRole("link", { name: "Dangers from blocked riders" }).click();
  await expectAccessible(page);
  await page.getByRole("button", { name: /^Keep Pothole/ }).click();
  await dialog.getByLabel("Reason").fill("Seen by the team");
  await dialog.getByRole("button", { name: "Keep" }).click();
  await expect(page.getByText("Nothing is waiting for you.")).toBeVisible();
});

test("rain is switched on for the whole city", async () => {
  await page.getByRole("navigation").getByRole("link", { name: "Warnings and weather" }).click();
  await page.getByRole("button", { name: "Switch on: Rain" }).click();
  await page.getByLabel("Reason").fill("It rains");
  await expectAccessible(page);
  await page.getByRole("button", { name: "Switch on", exact: true }).click();
  await expect(page.getByRole("article", { name: "Rain", exact: true })).toContainText("On until");
  await expectAccessible(page);
});

test("the record of actions is read by keyboard alone, with the largest text on a small screen", async () => {
  const reach = async (name: string) => {
    for (let presses = 0; presses < 60; presses += 1) {
      const isReached = await page.evaluate((wanted) => {
        const reached = document.activeElement;
        return (reached?.getAttribute("aria-label") ?? reached?.textContent)?.trim() === wanted;
      }, name);

      if (isReached) {
        return;
      }

      await page.keyboard.press("Tab");
    }

    throw new Error(`${name} can't be reached with the keyboard.`);
  };

  await page.setViewportSize({ width: 360, height: 740 });
  await page.goto("/");
  await expect(page.getByRole("heading", { name: "Home" })).toBeFocused();
  await reach("Text size");
  await page.keyboard.type("Largest");
  await expect(page.locator("html")).toHaveCSS("font-size", "32px");
  await reach("Record of actions");
  await page.keyboard.press("Enter");
  await expect(page.getByRole("heading", { name: "Record of actions" })).toBeFocused();
  await expect(page.getByRole("button", { name: "Show only Reader" }).first()).toBeVisible();
  await reach("Show only First Owner");
  await page.keyboard.press("Enter");
  await expect(page.getByRole("button", { name: "Stop showing only First Owner" })).toBeVisible();
  await expectAccessible(page);

  for (const path of [
    "/",
    "/map",
    "/reviews",
    "/doubted",
    "/riders",
    "/rechecks",
    "/warnings",
    "/rides",
    "/roads",
    "/films",
    "/marking",
    "/disagreements",
    "/models",
    "/sets",
    "/numbers",
    "/landmarks",
    "/staff",
    "/roles",
    "/settings",
    "/audit",
    "/memberships",
    "/recoveries",
    "/road-letters",
    "/offices",
    "/office-visits",
    "/sign-up",
    "/corrections",
    "/sudden-places",
  ]) {
    await page.goto(path);
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
    await expect(page.getByText("Loading")).toHaveCount(0);
    const extra = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    );
    expect(extra, path).toBeLessThanOrEqual(0);
    await expectAccessible(page);
  }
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
