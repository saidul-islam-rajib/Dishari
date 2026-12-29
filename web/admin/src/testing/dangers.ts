import conditions from "@config/conditions.json";
import catalogue from "@config/danger-types.json";
import type { Condition, Danger, DangerDetails, DangerPoint, DangerType } from "@/features/map/dangers.ts";
import { FakeServer } from "./server.tsx";

const placed = ["pothole", "road_block"];

export const dangerType = (key: string, more: Partial<DangerType> = {}): DangerType => ({
  type: {
    key,
    on: true,
    canBeMuted: true,
    placed: true,
    sized: key === "pothole",
    texts: catalogue.find((type) => type.key === key)?.texts ?? {},
  },
  closedByVisit: false,
  endsAfterMinutes: null,
  endsAfterLimits: null,
  recheckAfterHours: null,
  recheckAfterLimits: null,
  version: 1,
  ...more,
});

export const condition = (key: string, more: Partial<Condition> = {}): Condition => ({
  key,
  on: false,
  endsAt: null,
  minutes: { default: 60, minimum: 10, maximum: 720 },
  texts: conditions.find((known) => known.key === key)?.texts ?? {},
  version: 0,
  ...more,
});

export const danger = (
  id: string,
  { details, ...more }: Partial<Omit<Danger, "details">> & { details?: Partial<DangerDetails> } = {},
): Danger => ({
  id,
  details: {
    type: "pothole",
    place: { latitude: 23.8, longitude: 90.4 },
    direction: 90,
    lane: null,
    road: "Main",
    height: "Ground",
    nearOtherRoad: false,
    size: { depthCm: 8, widthCm: 40, lengthCm: null, sharpEdge: false },
    chosenLevel: null,
    source: "Rider",
    note: null,
    ...details,
  },
  level: "Serious",
  warns: true,
  state: "Active",
  confirmation: "NotVisited",
  confirmedAt: "2027-01-01T00:00:00Z",
  endsAt: null,
  ended: false,
  filled: false,
  recheckAt: null,
  wrongWarnings: 0,
  mergedInto: null,
  addedAt: "2027-01-01T00:00:00Z",
  changedAt: "2027-01-01T00:00:00Z",
  version: 1,
  ...more,
});

export const pointOf = ({ id, details, warns, version }: Danger): DangerPoint => ({
  id,
  type: details.type,
  ...details.place,
  warns,
  version,
});

export function startWithDangers(dangers: Danger[], permissions = ["dangers.view"]) {
  const server = new FakeServer(permissions)
    .on("GET /settings", () => ({
      "maps.provider": "test",
      "maps.google_browser_key": "",
      "maps.start_latitude": "23.8",
      "maps.start_longitude": "90.4",
      "maps.start_zoom": "12",
    }))
    .on("GET /admin/danger-types", () => placed.map((key) => dangerType(key)))
    .on("GET /admin/dangers/points", () => dangers.map(pointOf))
    .on("GET /admin/dangers", () => ({ items: dangers, hasMore: false }));

  for (const { id } of dangers) {
    server.on(`GET /admin/dangers/${id}`, () => dangers.find((known) => known.id === id));
  }

  return server;
}
