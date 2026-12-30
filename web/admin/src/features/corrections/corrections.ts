import { useQuery } from "@tanstack/react-query";
import { callLive, readLive } from "@/shared/session.ts";

export type CorrectedThing = "Danger" | "Landmark" | "NewLandmark";

export interface KnownPlace {
  name: string;
  place: { latitude: number; longitude: number };
  direction: number | null;
}

export interface Correction {
  id: string;
  thing: CorrectedThing;
  name: string | null;
  before: KnownPlace | null;
  latitude: number;
  longitude: number;
  metres: number | null;
  otherSide: boolean;
  note: string | null;
  sentAt: string;
}

const path = "/admin/corrections";

export const correctionsKey = ["corrections"];
export const useCorrections = () =>
  useQuery({ queryKey: correctionsKey, queryFn: () => readLive<Correction[]>(path) });

export const canBeRight = ({ thing, before }: Correction) => thing === "NewLandmark" || before !== null;

export const decide = (id: string, isRight: boolean, reason: string) =>
  callLive("POST", `${path}/decide`, { id, isRight, reason });
