import icons from "@config/icons.json";

const known: Record<string, string[]> = { ...icons.own, ...icons.lucide };
const dangers: Record<string, string> = icons.dangers;

export type IconName = keyof typeof icons.own | keyof typeof icons.lucide;

export const dangerIcon = (type: string) => (dangers[type] ?? icons.unknownDanger) as IconName;

export type OfficeKind = keyof typeof icons.offices;

export const officeKinds = Object.keys(icons.offices) as OfficeKind[];

export const officeIcon = (kind: OfficeKind) => icons.offices[kind] as IconName;

const papers: Record<string, string> = icons.papers;
const vehicles: Record<string, string> = icons.vehicles;
const services: Record<string, string> = icons.services;

export const paperIcon = (kind: string) => (papers[kind] ?? icons.unknownPaper) as IconName;

export const vehicleIcon = (kind: string) => (vehicles[kind] ?? icons.unknownVehicle) as IconName;

export const serviceIcon = (service: string) => (services[service] ?? icons.unknownService) as IconName;

export const linesOf = (name: IconName) => known[name] ?? [];
