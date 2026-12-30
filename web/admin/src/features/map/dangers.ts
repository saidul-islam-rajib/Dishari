import { useQuery } from "@tanstack/react-query";
import { useCallback } from "react";
import type { MapPlace } from "@/shared/map/adapter.ts";
import { readLive } from "@/shared/session.ts";
import { hasText, useTexts } from "@/shared/texts.ts";

export const roads = ["Main", "ServiceLane", "Alley"] as const;
export const lanes = ["Left", "Middle", "Right"] as const;
export const heights = ["Ground", "Raised", "Below"] as const;
export const sources = ["Team", "Rider", "Authority", "Other"] as const;
export const levels = ["Serious", "Ignorable"] as const;
export const states = ["Active", "Ended", "Repaired", "Merged", "Removed"] as const;

export type Confirmation = "NotVisited" | "Visited" | "RiderConfirmed" | "ApprovedFromEvidence";

export interface DangerDetails {
  type: string;
  place: { latitude: number; longitude: number };
  direction: number | null;
  lane: (typeof lanes)[number] | null;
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

export interface DangerFacts {
  details: DangerDetails;
  state: Exclude<(typeof states)[number], "Ended">;
  confirmation: Confirmation;
  confirmedAt: string;
  endsAt: string | null;
  filled: boolean;
  mergedInto: string | null;
}

export interface Danger extends DangerFacts {
  id: string;
  level: (typeof levels)[number];
  warns: boolean;
  ended: boolean;
  recheckAt: string | null;
  wrongWarnings: number;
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
  version: number;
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
    texts: Record<string, { name: string; warning: string; several?: string | null }>;
  };
  closedByVisit: boolean;
  endsAfterMinutes: number | null;
  endsAfterLimits: Limits | null;
  recheckAfterHours: number | null;
  recheckAfterLimits: Limits | null;
  version: number;
}

export type KnownType = Pick<DangerType, "type">;

export interface Condition {
  key: string;
  on: boolean;
  endsAt: string | null;
  minutes: Limits;
  texts: Record<string, { name: string }>;
  version: number;
}

export const conditionsKey = ["conditions"];
export const conditionsPath = "/admin/conditions";
export const dangerTypesPath = "/admin/danger-types";
export const dangersKey = ["dangers"];
export const dangerTypesKey = ["dangers", "types"];
export const dangersPath = "/admin/dangers";

export const refreshEvery = 30_000;
const shownDecimals = 5;
const quarter = 45;
const circle = 360;

export const useDangerTypes = () =>
  useQuery({ queryKey: dangerTypesKey, queryFn: () => readLive<DangerType[]>(dangerTypesPath) });

export const useKnownTypes = () =>
  useQuery({
    queryKey: [...dangerTypesKey, "known"],
    queryFn: async (): Promise<KnownType[]> =>
      (await readLive<DangerType["type"][]>("/danger-types")).map((type) => ({ type })),
  });

export const useConditions = () =>
  useQuery({
    queryKey: conditionsKey,
    queryFn: () => readLive<Condition[]>(conditionsPath),
    refetchInterval: refreshEvery,
  });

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
    gcTime: 0,
  });

const earthRadius = 6_371_000;
const radians = (degrees: number) => (degrees * Math.PI) / 180;

export function metresBetween(from: MapPlace, to: MapPlace) {
  const latitude = radians(to.latitude - from.latitude);
  const longitude = radians(to.longitude - from.longitude);
  const chord =
    Math.sin(latitude / 2) ** 2 +
    Math.cos(radians(from.latitude)) * Math.cos(radians(to.latitude)) * Math.sin(longitude / 2) ** 2;
  return 2 * earthRadius * Math.asin(Math.sqrt(chord));
}

export function useDangerTexts(types: KnownType[] = []) {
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
  const namePlace = useCallback(
    (latitude: number, longitude: number) =>
      write("dashboard.place_named", {
        latitude: latitude.toFixed(shownDecimals),
        longitude: longitude.toFixed(shownDecimals),
      }),
    [write],
  );

  function nameDirection(direction: number | null) {
    if (direction === null) {
      return write("dashboard.both_directions");
    }

    const key = `dashboard.direction.${(Math.round(direction / quarter) * quarter) % circle}`;
    return write("dashboard.degrees", { name: hasText(key) ? write(key) : "", degrees: direction });
  }

  return { nameType, nameDanger, namePlace, nameDirection };
}
