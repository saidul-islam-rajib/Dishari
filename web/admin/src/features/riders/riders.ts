import type { FraudSign, Report } from "@/features/reviews/reviews.ts";

export const stepKinds = ["Warning", "UploadLimit", "Suspension", "Block"] as const;
export const scopes = ["Everything", "Uploads"] as const;

export type StepKind = (typeof stepKinds)[number];

export interface Rider {
  accountId: string;
  trusted: boolean;
  trust: number;
  approved: number;
  rejected: number;
  signs: FraudSign[];
  lockedFiles: number;
  step: StepKind | null;
}

export interface Step {
  id: string;
  accountId: string;
  kind: StepKind;
  scope: (typeof scopes)[number];
  reason: string;
  givenBy: string;
  givenAt: string;
  endsAt: string | null;
  liftedAt: string | null;
  liftReason: string | null;
  question: string | null;
  askedAt: string | null;
  reply: string | null;
  repliedAt: string | null;
  inForce: boolean;
}

export interface StepList {
  steps: Step[];
  next: StepKind | null;
}

export interface StepReview {
  step: Step;
  mayDecide: boolean;
}

export interface StoppedViewer {
  accountId: string;
  stoppedAt: string;
  endsAt: string;
  mayDecide: boolean;
}

export interface DoubtedHole {
  id: string;
  number: number;
  type: string;
  place: Report["place"];
  riders: number;
  otherRiders: number;
  doubtedAt: string;
  mayDecide: boolean;
}

export interface SuddenPlace {
  id: string;
  place: Report["place"];
  direction: number | null;
  riders: number;
  brakes: number;
  swerves: number;
  lastHour: string;
}

export type RiderReport = Report & { state: "Waiting" | "Approved" | "Rejected" | "Unsure" };

export const ridersPath = "/admin/riders";
export const ridersKey = ["riders"];
export const viewersPath = "/admin/viewers";
export const viewersKey = ["viewers"];
export const doubtedKey = ["doubted"];
export const suddenPath = "/admin/sudden-places";
export const suddenKey = ["sudden-places"];
export const manageRiders = "riders.manage";
export const reviewReports = "reports.review";

const shownLetters = 8;

export const shortId = (id: string) => id.slice(-shownLetters);
export const pageOfRider = (id: string) => `/riders?rider=${id}`;
