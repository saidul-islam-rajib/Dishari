import { useQuery } from "@tanstack/react-query";
import { fetchIdentityFile, readIdentity } from "@/shared/session.ts";
import { hasText, useTexts } from "@/shared/texts.ts";
import type { Tone } from "@/shared/ui/layout.tsx";
import { usePaged } from "@/shared/ui/paged.tsx";

export type RiderState = "Open" | "Waiting" | "Refused" | "Approved" | "Stopped";
export type PaperState = "Waiting" | "Accepted" | "Refused";
export type StepState = "Missing" | "Given" | "Waiting" | "Refused" | "Ended" | "Accepted";
export type PaperSide = "Front" | "Back";

export interface CheckRow {
  accountId: string;
  name: string;
  vehicle: string | null;
  city: string | null;
  state: RiderState | null;
  papers: number;
  since: string;
}

export interface SidePicture {
  side: PaperSide;
  picture: string;
}

export interface TeamPaper {
  id: string;
  kind: string;
  vehicleId: string | null;
  state: PaperState;
  number: string | null;
  lastDay: string | null;
  givenAt: string;
  refusal: { reason: string; note: string | null } | null;
  pictures: SidePicture[];
  othersWithNumber: number;
}

export interface TeamVehicle {
  vehicle: {
    id: string;
    kind: string;
    brand: string;
    model: string;
    color: string;
    year: number;
    plate: string;
    isOwn: boolean;
    isInUse: boolean;
  };
  othersWithPlate: number;
}

export interface PaperStep {
  paper: string;
  state: StepState;
  neededFrom: string | null;
  lastDay: string | null;
  hasNewer: boolean;
}

export interface TeamRider {
  city: string;
  invitedBy: string | null;
  state: RiderState;
  reason: string | null;
  openedAt: string;
  sentAt: string | null;
  lessonPassedAt: string | null;
  vehicles: TeamVehicle[];
  steps: PaperStep[];
  goodUntil: string | null;
  canBeApproved: boolean;
  work: WorkState | null;
}

export type WorkPhotoState = "None" | "Waiting" | "Refused" | "Accepted";

export interface WorkState {
  state: WorkPhotoState;
  goodUntil: string;
  offReason: string | null;
}

export interface WorkPhoto {
  accountId: string;
  name: string;
  vehicle: string | null;
  needsHelmet: boolean;
  picture: string;
  facePicture: string | null;
  sentAt: string;
  goodUntil: string;
  note: string | null;
  refusedInARow: number;
}

export interface WorkPhotoList {
  waiting: WorkPhoto[];
  refusals: (Refusal & { closesWork: boolean; onlyWithHelmet: boolean })[];
}

export interface RiderAccount {
  accountId: string;
  name: string;
  vehicle: string | null;
  plate: string | null;
  city: string;
  state: RiderState;
  mayRide: boolean;
  openedAt: string;
}

export interface TeamPerson {
  accountId: string;
  name: string;
  isWoman: boolean | null;
  rider: TeamRider | null;
  papers: TeamPaper[];
}

type Texts<T> = Record<string, T>;

export interface PaperKind {
  key: string;
  hasLastDay: boolean;
  texts: Texts<{ name: string; help: string }>;
}

export interface Refusal {
  key: string;
  needsNote: boolean;
  texts: Texts<string>;
}

export interface PaperWords {
  papers: PaperKind[];
  refusals: Refusal[];
}

export const papersPath = "/admin/papers";
export const ridersPath = "/admin/riders";
export const workPhotosPath = "/admin/work-photos";
export const papersKey = ["papers"];
const waitingKey = [...papersKey, "waiting"];
const secondsBetween = 30_000;

export const personKey = (accountId: string) => [...papersKey, "person", accountId];

export const useWaiting = () =>
  useQuery({
    queryKey: waitingKey,
    queryFn: () => readIdentity<CheckRow[]>(papersPath),
    refetchInterval: secondsBetween,
  });

export const useWorkPhotos = () =>
  useQuery({
    queryKey: [...waitingKey, "photos"],
    queryFn: () => readIdentity<WorkPhotoList>(workPhotosPath),
    refetchInterval: secondsBetween,
  });

export const useRiderAccounts = (filter: Record<string, string>) =>
  usePaged<RiderAccount>({
    queryKey: [...waitingKey, "riders"],
    path: ridersPath,
    filter,
    from: "after",
    idOf: ({ accountId }) => accountId,
    load: readIdentity,
  });

export const usePaperWords = () =>
  useQuery({
    queryKey: ["paper-words"],
    queryFn: () => readIdentity<PaperWords>(`${papersPath}/words`),
    staleTime: Number.POSITIVE_INFINITY,
  });

export const openPicture = (id: string) => fetchIdentityFile(`${papersPath}/picture`, { id });

export const stateTones: Record<StepState | RiderState, Tone> = {
  Missing: "quiet",
  Given: "quiet",
  Open: "quiet",
  Waiting: "info",
  Refused: "bad",
  Ended: "bad",
  Stopped: "bad",
  Accepted: "good",
  Approved: "good",
};

export function usePaperNames(words: Partial<PaperWords> | undefined) {
  const { write, language } = useTexts();
  const pick = <T>(texts: Texts<T> | undefined) => texts?.[language] ?? texts?.en;
  const nameVehicle = (kind: string) => {
    const key = `app.vehicle.${kind}`;
    return hasText(key) ? write(key) : kind;
  };

  return {
    nameVehicle,
    namePaper: (key: string) => pick(words?.papers?.find((paper) => paper.key === key)?.texts)?.name ?? key,
    nameRefusal: (key: string) => pick(words?.refusals?.find((reason) => reason.key === key)?.texts) ?? key,
  };
}
