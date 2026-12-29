import cameras from "@config/other-cameras.json";
import limits from "@config/rides.json";
import { ApiError } from "@/shared/api.ts";

export interface RoutePoint {
  at: number;
  latitude: number;
  longitude: number;
  accuracyMetres: number;
  speed: number | null;
  direction: number | null;
  pretended: boolean;
}

export type RoutePlace = Omit<RoutePoint, "speed"> & { speed: number };

const metresPerDegree = 111_195;
const degreesInCircle = 360;
const second = 1000;
const minute = 60 * second;
const hour = 60 * minute;

const toRadians = (degrees: number) => (degrees * Math.PI) / 180;

function measure(from: RoutePoint, to: RoutePoint) {
  const north = (to.latitude - from.latitude) * metresPerDegree;
  const east = (to.longitude - from.longitude) * metresPerDegree * Math.cos(toRadians(from.latitude));
  const direction = (Math.atan2(east, north) * 180) / Math.PI;
  return { metres: Math.hypot(north, east), direction: (direction + degreesInCircle) % degreesInCircle };
}

function readNumber(point: Element, name: string) {
  const text = [...point.getElementsByTagName("*")].find(
    (element) => element.localName === name,
  )?.textContent;
  const value = Number(text);
  return text && Number.isFinite(value) ? value : null;
}

export function readGpx(text: string): RoutePoint[] {
  const points = [...new DOMParser().parseFromString(text, "application/xml").getElementsByTagName("*")]
    .filter((element) => element.localName === "trkpt")
    .map((point) => {
      const time = [...point.children].find((element) => element.localName === "time")?.textContent;
      const dilution = readNumber(point, "hdop");
      return {
        at: Date.parse(time ?? ""),
        latitude: Number(point.getAttribute("lat") ?? Number.NaN),
        longitude: Number(point.getAttribute("lon") ?? Number.NaN),
        accuracyMetres: dilution === null ? cameras.accuracyMetres : dilution * cameras.metresPerDilution,
        speed: readNumber(point, "speed"),
        direction: null,
        pretended: false,
      };
    })
    .filter((point) => [point.at, point.latitude, point.longitude].every(Number.isFinite))
    .sort((first, next) => first.at - next.at);

  if (points.length < 2) {
    throw new ApiError(0, [{ code: "dashboard.film_route_unreadable" }]);
  }

  return points;
}

export function findPlace(route: RoutePoint[], at: number): RoutePlace | undefined {
  const next = route.findIndex((point) => point.at >= at);
  const after = route[next];
  const before = after?.at === at && next === 0 ? after : route[next - 1];
  const end = before === after ? route[1] : after;

  if (!before || !end || end.at - before.at > limits.longestGapMs || end.at === before.at) {
    return undefined;
  }

  const share = (at - before.at) / (end.at - before.at);
  const between = (from: number, to: number) => from + (to - from) * share;
  const { metres, direction } = measure(before, end);
  const measured = metres / ((end.at - before.at) / second);
  return {
    at,
    latitude: between(before.latitude, end.latitude),
    longitude: between(before.longitude, end.longitude),
    accuracyMetres: Math.max(before.accuracyMetres, end.accuracyMetres),
    speed: between(before.speed ?? measured, end.speed ?? measured),
    direction: before.direction ?? Math.round(direction) % degreesInCircle,
    pretended: before.pretended || end.pretended,
  };
}

const isInside = (route: RoutePoint[], from: number, to: number) =>
  from >= (route[0]?.at ?? Number.POSITIVE_INFINITY) && to <= (route.at(-1)?.at ?? 0);

export function findShiftHours(route: RoutePoint[], from: number, to: number): number | undefined {
  const steps = (cameras.largestShiftHours * hour) / (cameras.shiftStepMinutes * minute);
  const shifts = Array.from({ length: steps + 1 }, (_, step) => step * cameras.shiftStepMinutes * minute);
  const found = shifts
    .flatMap((shift) => [shift, -shift])
    .find((shift) => isInside(route, from + shift, to + shift));
  return found === undefined ? undefined : found / hour;
}
