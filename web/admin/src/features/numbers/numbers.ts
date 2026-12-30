import { useQuery } from "@tanstack/react-query";
import { readSupport } from "@/shared/session.ts";
import type { IconName } from "@/shared/ui/icons.ts";

export const kindIcons = {
  Ambulance: "siren",
  Police: "shield-check",
  Fire: "flame",
  Hospital: "hospital",
  RoadOffice: "landmark",
  Other: "phone",
} as const satisfies Record<string, IconName>;

export type NumberKind = keyof typeof kindIcons;

export const numberKinds = Object.keys(kindIcons) as NumberKind[];

export interface OpenHours {
  from: string;
  to: string;
}

export interface EmergencyNumber {
  id: string;
  kind: NumberKind;
  office: string;
  number: string;
  source: string;
  hours: OpenHours | null;
  place: number;
  checkedAt: string | null;
  needsCheck: boolean;
  version: number;
}

const minutes = 5;

export const shortTime = (time: string) => time.slice(0, minutes);

export const numbersPath = "/admin/numbers";
export const numbersKey = ["numbers"];
export const useNumbers = () =>
  useQuery({ queryKey: numbersKey, queryFn: () => readSupport<EmergencyNumber[]>(numbersPath) });
