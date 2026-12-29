import type { Setting } from "@/features/settings/settings.ts";

export const orderKey = "codes.order";
export const contactKey = "accounts.sign_up_with";
export const ruleKeys = [
  "codes.digits",
  "codes.valid_seconds",
  "codes.tries",
  "codes.resend_seconds",
  "codes.per_hour",
  "codes.keep_hours",
];

export interface Way {
  name: string;
  textKey: string;
  settingKey: string;
  isOn: boolean;
  isEmail: boolean;
}

const email = "email";
const separator = ", ";

export function readWays(settings: Setting[]): Way[] {
  const values = new Map(settings.map(({ key, value }) => [key, value]));

  return (values.get(orderKey) ?? "")
    .split(",")
    .map((name) => name.trim())
    .filter(Boolean)
    .map((name) => {
      const id = name.toLowerCase();
      const settingKey = `codes.${id}_on`;
      return {
        name,
        textKey: `dashboard.way_${id}`,
        settingKey,
        isOn: values.get(settingKey) === "true",
        isEmail: id === email,
      };
    });
}

export function moveWay(ways: Way[], name: string, by: -1 | 1): string {
  const names = ways.map((way) => way.name);
  const from = names.indexOf(name);
  names.splice(from + by, 0, ...names.splice(from, 1));
  return names.join(separator);
}

export function findFirst(settings: Setting[]): { asksEmail: boolean; ways: Way[] } {
  const open = readWays(settings).filter(({ isOn }) => isOn);
  const contact = settings.find(({ key }) => key === contactKey)?.value;
  const asksEmail = contact === "Either" ? open[0]?.isEmail === true : contact === "Email";

  return { asksEmail, ways: open.filter(({ isEmail }) => isEmail === asksEmail) };
}
