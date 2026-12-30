import icons from "@config/icons.json";

const known: Record<string, string[]> = { ...icons.own, ...icons.lucide };
const dangers: Record<string, string> = icons.dangers;

export type IconName = keyof typeof icons.own | keyof typeof icons.lucide;

export const dangerIcon = (type: string) => (dangers[type] ?? icons.unknownDanger) as IconName;

export type OfficeKind = keyof typeof icons.offices;

export const officeKinds = Object.keys(icons.offices) as OfficeKind[];

export const officeIcon = (kind: OfficeKind) => icons.offices[kind] as IconName;

export const linesOf = (name: IconName) => known[name] ?? [];
