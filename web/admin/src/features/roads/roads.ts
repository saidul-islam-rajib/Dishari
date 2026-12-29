import { useQuery } from "@tanstack/react-query";
import { useMemo } from "react";
import { ApiError } from "@/shared/api.ts";
import type { MapLine, MapPlace } from "@/shared/map/adapter.ts";
import { callLive, readLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import type { RoadPart, roadHeights, roadKinds } from "./stretches.ts";

export interface RoadLine {
  id: string;
  road: (typeof roadKinds)[number];
  height: (typeof roadHeights)[number];
  points: MapPlace[];
  lanes: { count: number; metres: number; rides: number } | null;
  rides: number;
  learnedAt: string;
  version: number;
}

export interface Taught {
  newLines: number;
  betterLines: number;
}

export const roadsKey = ["roads"];
const path = "/admin/road-lines";
const nothingLearned = "roads.nothing_learned";

export const useRoadLines = (isWanted = true) =>
  useQuery({ queryKey: roadsKey, queryFn: () => readLive<RoadLine[]>(path), enabled: isWanted });

export function useRoadNames() {
  const { write } = useTexts();
  return useMemo(
    () => ({
      nameRoad: ({ road, height }: Pick<RoadLine, "road" | "height">) =>
        write("dashboard.road_line", {
          road: write(`dashboard.road.${road}`),
          height: write(`dashboard.height.${height}`),
        }),
    }),
    [write],
  );
}

export function useKnownLines(lines: RoadLine[] | undefined, chosen?: string): MapLine[] {
  const { nameRoad } = useRoadNames();
  return useMemo(
    () =>
      (lines ?? []).map((line) => ({
        id: line.id,
        points: line.points,
        title: nameRoad(line),
        look: line.id === chosen ? "chosen" : "known",
      })),
    [lines, nameRoad, chosen],
  );
}

export const removeRoad = ({ id, version }: RoadLine, reason: string) =>
  callLive("POST", `${path}/remove`, { id, version, reason });

export async function teachRoads(
  lessons: RoadPart[][],
  findId: (lesson: number) => string,
  reason: string,
): Promise<Taught> {
  const taught: Taught = { newLines: 0, betterLines: 0 };
  let refusal: ApiError | undefined;

  for (const [index, parts] of lessons.entries()) {
    try {
      const { newLines, betterLines } = await callLive<Taught>("POST", `${path}/learn`, {
        id: findId(index),
        parts,
        reason,
      });
      taught.newLines += newLines;
      taught.betterLines += betterLines;
    } catch (error) {
      if (!(error instanceof ApiError) || error.problems.some(({ code }) => code !== nothingLearned)) {
        throw error;
      }

      refusal = error;
    }
  }

  if (taught.newLines + taught.betterLines === 0) {
    throw refusal ?? new ApiError(0, [{ code: nothingLearned }]);
  }

  return taught;
}
