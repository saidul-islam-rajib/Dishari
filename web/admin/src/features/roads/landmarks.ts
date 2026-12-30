import { useQuery } from "@tanstack/react-query";
import { callLive, readLive } from "@/shared/session.ts";

export interface Landmark {
  id: string;
  name: string;
  latitude: number;
  longitude: number;
  version: number;
}

export type LandmarkDraft = Omit<Landmark, "latitude" | "longitude"> & {
  latitude: string;
  longitude: string;
};

const path = "/admin/landmarks";

export const landmarksKey = ["landmarks"];
export const useLandmarks = () =>
  useQuery({ queryKey: landmarksKey, queryFn: () => readLive<Landmark[]>(path) });

const toNumber = (written: string) => (written.trim() === "" ? null : Number(written));

export const saveLandmark = (
  { id, version }: LandmarkDraft,
  { latitude = "", longitude = "", ...rest }: Record<string, string>,
) =>
  callLive("PUT", path, {
    ...rest,
    id,
    version,
    latitude: toNumber(latitude),
    longitude: toNumber(longitude),
  });

export const removeLandmark = ({ id, version }: Landmark, reason: string) =>
  callLive("POST", `${path}/remove`, { id, version, reason });
