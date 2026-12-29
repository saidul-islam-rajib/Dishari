import { useQuery } from "@tanstack/react-query";
import { useCallback } from "react";
import { readLive } from "@/shared/session.ts";
import { hasText, useTexts } from "@/shared/texts.ts";

export const roads = ["Main", "ServiceLane", "Alley"] as const;
export const heights = ["Ground", "Raised", "Below"] as const;
export const sources = ["Rider", "Team", "Authority", "Other"] as const;
export const levels = ["Serious", "Ignorable"] as const;
export const states = ["Active", "Ended", "Repaired", "Merged", "Removed"] as const;

export type Confirmation = "NotVisited" | "Visited" | "RiderConfirmed" | "ApprovedFromEvidence";

export interface DangerDetails {
  type: string;
  place: { latitude: number; longitude: number };
  direction: number | null;
  road: (typeof roads)[number];
  height: (typeof heights)[number];
  nearOtherRoad: boolean;
  size: {
    depthCm: number | null;
    widthCm: number | null;
    lengthCm: number | null;
    sharpEdge: boolean;
  } | null;
  chosenLevel: (typeof levels)[number] | null;
  source: (typeof sources)[number];
  note: string | null;
}

export interface Danger {
  id: string;
  details: DangerDetails;
  level: (typeof levels)[number];
  warns: boolean;
  state: Exclude<(typeof states)[number], "Ended">;
  confirmation: Confirmation;
  confirmedAt: string;
  endsAt: string | null;
  ended: boolean;
  filled: boolean;
  recheckAt: string | null;
  mergedInto: string | null;
  addedAt: string;
  changedAt: string;
  version: number;
}

export interface DangerPoint {
  id: string;
  type: string;
  latitude: number;
  longitude: number;
  warns: boolean;
}

export interface Limits {
  default: number;
  minimum: number;
  maximum: number;
}

export interface DangerType {
  type: {
    key: string;
    on: boolean;
    canBeMuted: boolean;
    placed: boolean;
    sized: boolean;
    texts: Record<string, { name: string; warning: string }>;
  };
  closedByVisit: boolean;
  endsAfterMinutes: number | null;
  endsAfterLimits: Limits | null;
  recheckAfterHours: number | null;
  recheckAfterLimits: Limits | null;
  version: number;
}

export const dangersKey = ["dangers"];
export const dangerTypesKey = ["dangers", "types"];
export const dangersPath = "/admin/dangers";

const refreshEvery = 30_000;
const shownDecimals = 5;
const quarter = 45;
const circle = 360;

export const useDangerTypes = () =>
  useQuery({ queryKey: dangerTypesKey, queryFn: () => readLive<DangerType[]>("/admin/danger-types") });

export const useDangerPoints = (query: string) =>
  useQuery({
    queryKey: [...dangersKey, "points", query],
    queryFn: () => readLive<DangerPoint[]>(`${dangersPath}/points${query}`),
    refetchInterval: refreshEvery,
  });

export const useDanger = (id: string) =>
  useQuery({
    queryKey: [...dangersKey, "one", id],
    queryFn: () => readLive<Danger>(`${dangersPath}/${id}`),
    staleTime: 0,
  });

export function useDangerTexts(types: DangerType[] = []) {
  const { write, language } = useTexts();
  const nameType = useCallback(
    (key: string) => {
      const texts = types.find(({ type }) => type.key === key)?.type.texts;
      return (texts?.[language] ?? texts?.en)?.name ?? key;
    },
    [types, language],
  );
  const nameDanger = useCallback(
    (type: string, latitude: number, longitude: number) =>
      write("dashboard.danger_named", {
        type: nameType(type),
        latitude: latitude.toFixed(shownDecimals),
        longitude: longitude.toFixed(shownDecimals),
      }),
    [write, nameType],
  );

  function nameDirection(direction: number | null) {
    if (direction === null) {
      return write("dashboard.both_directions");
    }

    const key = `dashboard.direction.${(Math.round(direction / quarter) * quarter) % circle}`;
    return write("dashboard.degrees", { name: hasText(key) ? write(key) : "", degrees: direction });
  }

  return { nameType, nameDanger, nameDirection };
}
