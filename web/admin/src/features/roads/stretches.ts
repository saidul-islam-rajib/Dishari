import holeMap from "@config/hole-map.json";
import type { TrackPoint } from "@/shared/ownRides.ts";

export const roadKinds = ["Main", "ServiceLane", "Alley"] as const;
export const roadHeights = ["Ground", "Raised", "Below"] as const;

export interface Stretch {
  from: number;
  to: number;
  road: (typeof roadKinds)[number] | null;
  height: (typeof roadHeights)[number];
}

export interface RoadPart {
  road: (typeof roadKinds)[number];
  height: Stretch["height"];
  fixes: {
    latitude: number;
    longitude: number;
    accuracyMetres: number;
    seconds: number;
    pretended: boolean;
  }[];
}

const second = 1000;
const { maximumFixes, maximumParts } = holeMap.roads;

export const wholeRide = (points: TrackPoint[]): Stretch[] => [
  { from: 0, to: points.length - 1, road: "Main", height: "Ground" },
];

export function cutAt(
  stretches: Stretch[],
  points: TrackPoint[],
  { latitude, longitude }: Pick<TrackPoint, "latitude" | "longitude">,
): Stretch[] {
  const width = Math.cos((latitude * Math.PI) / 180);
  const awayFrom = (point: TrackPoint) =>
    Math.hypot(point.latitude - latitude, (point.longitude - longitude) * width);
  const { at } = points.reduce(
    (best, point, index) => {
      const away = awayFrom(point);
      return away < best.away ? { at: index, away } : best;
    },
    { at: 0, away: Number.POSITIVE_INFINITY },
  );
  return stretches.flatMap((stretch) =>
    stretch.from < at && at < stretch.to
      ? [
          { ...stretch, to: at },
          { ...stretch, from: at },
        ]
      : [stretch],
  );
}

export const joinWithBefore = (stretches: Stretch[], index: number): Stretch[] =>
  stretches.flatMap((stretch, at) => {
    const next = stretches[at + 1];
    return at === index ? [] : at === index - 1 && next ? [{ ...stretch, to: next.to }] : [stretch];
  });

function toParts(stretches: Stretch[], points: TrackPoint[], mostFixes: number): RoadPart[] {
  return stretches.flatMap(({ from, to, road, height }) => {
    if (road === null) {
      return [];
    }

    const steps = mostFixes - 1;
    return Array.from({ length: Math.ceil((to - from) / steps) }, (_, piece) => ({
      road,
      height,
      fixes: points
        .slice(from + piece * steps, Math.min(from + (piece + 1) * steps, to) + 1)
        .map(({ latitude, longitude, accuracyMetres, atMs, pretended }) => ({
          latitude,
          longitude,
          accuracyMetres,
          seconds: atMs / second,
          pretended,
        })),
    }));
  });
}

export function toLessons(
  stretches: Stretch[],
  points: TrackPoint[],
  mostFixes = maximumFixes,
  mostParts = maximumParts,
): RoadPart[][] {
  const lessons: RoadPart[][] = [];
  let fixes = 0;

  for (const part of toParts(stretches, points, mostFixes)) {
    const last = lessons.at(-1);

    if (last && last.length < mostParts && fixes + part.fixes.length <= mostFixes) {
      last.push(part);
      fixes += part.fixes.length;
    } else {
      lessons.push([part]);
      fixes = part.fixes.length;
    }
  }

  return lessons;
}
