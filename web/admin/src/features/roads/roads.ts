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
  name: string | null;
}

export interface LaneScore {
  sureRight: number;
  sureWrong: number;
  unsureRight: number;
  unsureWrong: number;
}

export interface Taught {
  newLines: number;
  betterLines: number;
  lane: LaneScore;
}

const noLanes: LaneScore = { sureRight: 0, sureWrong: 0, unsureRight: 0, unsureWrong: 0 };

const addLanes = (one: LaneScore, other: LaneScore): LaneScore => ({
  sureRight: one.sureRight + other.sureRight,
  sureWrong: one.sureWrong + other.sureWrong,
  unsureRight: one.unsureRight + other.unsureRight,
  unsureWrong: one.unsureWrong + other.unsureWrong,
});

const percent = 100;

export function readLaneShares({ sureRight, sureWrong, unsureRight, unsureWrong }: LaneScore) {
  const sure = sureRight + sureWrong;
  const all = sure + unsureRight + unsureWrong;
  const share = (part: number, whole: number) => (whole === 0 ? 0 : Math.round((part / whole) * percent));
  return all === 0
    ? null
    : {
        all,
        sure: share(sure, all),
        right: share(sureRight, sure),
        guess: share(sureRight + unsureRight, all),
      };
}

export const roadsKey = ["roads"];
const path = "/admin/road-lines";
const nothingLearned = "roads.nothing_learned";

export const useRoadLines = (isWanted = true) =>
  useQuery({ queryKey: roadsKey, queryFn: () => readLive<RoadLine[]>(path), enabled: isWanted });

export const useLaneScore = () =>
  useQuery({ queryKey: [...roadsKey, "lanes"], queryFn: () => readLive<LaneScore>(`${path}/lane-score`) });

export function useRoadNames() {
  const { write } = useTexts();
  return useMemo(
    () => ({
      nameRoad: ({
        road,
        height,
        name,
      }: Pick<RoadLine, "road" | "height"> & Partial<Pick<RoadLine, "name">>) => {
        const line = write("dashboard.road_line", {
          road: write(`dashboard.road.${road}`),
          height: write(`dashboard.height.${height}`),
        });
        return name ? write("dashboard.road_line_named", { name, line }) : line;
      },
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

export const renameRoad = ({ id, version }: RoadLine, name: string, reason: string) =>
  callLive("POST", `${path}/name`, { id, version, name, reason });

export async function teachRoads(
  lessons: RoadPart[][],
  findId: (lesson: number) => string,
  reason: string,
): Promise<Taught> {
  const taught: Taught = { newLines: 0, betterLines: 0, lane: noLanes };
  let refusal: ApiError | undefined;

  for (const [index, parts] of lessons.entries()) {
    try {
      const { newLines, betterLines, lane } = await callLive<Taught>("POST", `${path}/learn`, {
        id: findId(index),
        parts,
        reason,
      });
      taught.newLines += newLines;
      taught.betterLines += betterLines;
      taught.lane = addLanes(taught.lane, lane);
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
