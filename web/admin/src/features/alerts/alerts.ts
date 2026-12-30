import { useQuery } from "@tanstack/react-query";
import type { MapPlace } from "@/shared/map/adapter.ts";
import { usePublicSettings } from "@/shared/publicSettings.ts";
import { read, readSupport } from "@/shared/session.ts";

export const alertResults = ["Helped", "FalseAlarm", "PassedOn", "NotReached"] as const;

export type AlertResult = (typeof alertResults)[number];

export type AlertStepKind =
  "Taken" | "TakenOver" | "WarnedAgain" | "CalledRider" | "CalledContact" | "CalledEmergency" | "Closed";

export interface AlertRow {
  id: string;
  source: "Button" | "Crash";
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

const second = 1000;

function useLookEvery() {
  const settings = usePublicSettings();
  const seconds = Number(settings.data?.["duty.look_seconds"]);
  return seconds > 0 && seconds * second;
}

function useWatched<T>(queryKey: string[], path: string) {
  return useQuery({
    queryKey,
    queryFn: () => readSupport<T>(path),
    refetchInterval: useLookEvery(),
    refetchIntervalInBackground: true,
  });
}

export const useAlerts = () => useWatched<AlertRow[]>(alertsKey, alertsPath);
export const useAlert = (id: string) => useWatched<AlertForTeam>([...alertsKey, id], `${alertsPath}/${id}`);
export const useDuty = () => useWatched<Duty>(dutyKey, dutyPath);

export const useOwnId = () =>
  useQuery({ queryKey: ["account"], queryFn: () => read<{ id: string }>("/account") }).data?.id;

export const isWaiting = (alert: AlertRow) => alert.state === "Open" && alert.takenBy === null;
