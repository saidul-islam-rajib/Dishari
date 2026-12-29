import { useQuery } from "@tanstack/react-query";
import type { PageOf } from "./api.ts";
import { readEvidence } from "./session.ts";

export interface OwnRide {
  id: string;
  startedAt: string;
}

export interface TrackPoint {
  atMs: number;
  latitude: number;
  longitude: number;
  accuracyMetres: number;
  speed: number | null;
  direction: number | null;
  pretended: boolean;
}

export interface RideRoute extends OwnRide {
  points: TrackPoint[];
  bumps: { atMs: number; speed: number; strength: number; startsDown: boolean; shape: number[] }[];
}

export const useOwnRides = () =>
  useQuery({
    queryKey: ["evidence", "own-rides"],
    queryFn: () => readEvidence<PageOf<OwnRide>>("/rides"),
  });

export const readOwnRide = (id: string) => readEvidence<RideRoute>(`/rides/${id}`);
