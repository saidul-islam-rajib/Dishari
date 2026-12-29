import AxeBuilder from "@axe-core/playwright";
import { expect, type Page } from "@playwright/test";
import { Secret, TOTP } from "otpauth";

export interface Person {
  number: string;
  password: string;
  secret: string;
}

const period = 30_000;
const used = new Map<string, number>();

export async function nextCode(secret: string) {
  const last = used.get(secret) ?? 0;
  const next = Math.max(last + 1, Math.floor(Date.now() / period));
  const wait = next * period - Date.now() - period;

  if (wait > 0) {
    await new Promise((resolve) => setTimeout(resolve, wait));
  }

  used.set(secret, next);
  return new TOTP({ secret: Secret.fromBase32(secret) }).generate({ timestamp: next * period });
}

export async function join(page: Page, person: Omit<Person, "secret">): Promise<Person> {
  const secret = ((await page.locator("figcaption code").textContent()) ?? "").replaceAll(" ", "");
  await page.getByLabel("New password").fill(person.password);
  await page.getByLabel("Code from the app").fill(await nextCode(secret));
  await page.getByRole("button", { name: "Join the team" }).click();
  await expect(page.getByRole("heading", { name: "Your spare codes" })).toBeVisible();
  return { ...person, secret };
}

export async function signIn(page: Page, person: Person) {
  await page.getByLabel("Phone number").fill(person.number);
  await page.getByLabel("Password").fill(person.password);
  await page.getByLabel("Authenticator code").fill(await nextCode(person.secret));
  await page.getByRole("button", { name: "Sign in", exact: true }).click();
}

export async function expectAccessible(page: Page) {
  for (const colorScheme of ["dark", "light"] as const) {
    await page.emulateMedia({ colorScheme });
    const { violations } = await new AxeBuilder({ page }).analyze();
    const found = violations.map(({ id, nodes }) => ({ id, where: nodes.map((node) => node.html) }));
    expect(found, `in the ${colorScheme} look`).toEqual([]);
  }
}
