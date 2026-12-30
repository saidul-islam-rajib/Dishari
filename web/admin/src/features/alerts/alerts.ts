import type { MapPlace } from "@/shared/map/adapter.ts";
import { useWatched } from "@/shared/useWatched.ts";

export const alertResults = ["Helped", "FalseAlarm", "PassedOn", "NotReached"] as const;

export type AlertResult = (typeof alertResults)[number];

export type AlertStepKind =
  "Taken" | "TakenOver" | "WarnedAgain" | "CalledRider" | "CalledContact" | "CalledEmergency" | "Closed";

export interface AlertRow {
  id: string;
  source: "Button" | "Crash" | "Shake" | "Secret" | "Ride";
  isPractice: boolean;
  state: "Open" | "Closed";
  raisedAt: string;
  receivedAt: string;
  place: string | null;
  takenBy: string | null;
  warnings: number;
  closedAt: string | null;
  result: AlertResult | null;
}

export interface AlertForTeam {
  alert: AlertRow;
  place: (MapPlace & { accuracyMetres: number; at: string; words: string | null }) | null;
  mapLink: string | null;
  number: string | null;
  emergencyNumber: string;
  contacts: {
    id: string;
    name: string;
    state: "Waiting" | "Sent" | "ByPhone" | "Failed";
    number: string | null;
  }[];
  steps: { kind: AlertStepKind; at: string; by: string | null; contact: string | null }[];
  note: string | null;
  question: SafetyQuestion | null;
}

export interface SafetyQuestion {
  reason: "LongStop" | "OtherRoad";
  isCustomer: boolean;
  askedAt: string;
  seenAt: string | null;
  answer: "Okay" | "NotOkay" | null;
  answeredAt: string | null;
}

export interface Duty {
  until: string | null;
  onDuty: { accountId: string; since: string; until: string }[];
}

export const alertsPath = "/admin/alerts";
export const dutyPath = "/admin/duty";
export const alertsKey = ["alerts"];
export const dutyKey = ["duty"];
export const answerAlerts = "emergency_alerts.answer";

const lookSetting = "duty.look_seconds";

export const useAlerts = () => useWatched<AlertRow[]>(alertsKey, alertsPath, lookSetting);
export const useAlert = (id: string) =>
  useWatched<AlertForTeam>([...alertsKey, id], `${alertsPath}/${id}`, lookSetting);
export const useDuty = () => useWatched<Duty>(dutyKey, dutyPath, lookSetting);

export const isWaiting = (alert: AlertRow) => alert.state === "Open" && alert.takenBy === null;
