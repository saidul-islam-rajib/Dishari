import { useQuery } from "@tanstack/react-query";
import { readSupport } from "@/shared/session.ts";
import type { OfficeKind } from "@/shared/ui/icons.ts";

export interface OpenHours {
  from: string;
  to: string;
}

export interface EmergencyNumber {
  id: string;
  kind: OfficeKind;
  office: string;
  number: string;
  source: string;
  hours: OpenHours | null;
  place: number;
  roads: string[];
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
