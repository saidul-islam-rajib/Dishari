import type { DangerDetails } from "@/features/map/dangers.ts";
import type { MapPlace } from "@/shared/map/adapter.ts";
import type { TextKey } from "@/shared/texts.ts";

export interface ReportFile {
  id: string;
  kind: "Picture" | "Video" | null;
  state: "Open" | "Received" | "Checked" | "Locked" | "Leaving" | "Deleted" | null;
  refusal: string | null;
  hidden: boolean;
}

export interface ModelFind {
  model: number;
  certainty: number;
  chance: number;
  widthMetres: number;
  alone: boolean;
}

export interface Report {
  id: string;
  type: string;
  place: MapPlace;
  accuracyMetres: number | null;
  direction: number | null;
  height: DangerDetails["height"];
  note: string | null;
  seenAt: string;
  sentAt: string;
  files: ReportFile[];
  find: ModelFind | null;
  answer: "Yes" | "No" | "NotSure" | null;
}

export type FraudSign =
  | "PretendedPlace"
  | "PlaceNotConfirmed"
  | "WasElsewhere"
  | "TooFast"
  | "RepeatedReport"
  | "NewRider"
  | "TravelTogether"
  | "LowTrust"
  | "BlockedRider";

export interface ReviewTurn {
  item: {
    report: Report;
    joined: Report[];
    support: { riders: number; trips: number };
    signs: FraudSign[];
    heldUntil: string;
    surePercent: number;
  } | null;
  waiting: number;
}

export const describeFind = (
  { chance, widthMetres }: ModelFind,
  surePercent: number,
): { answer: TextKey; percent: number; width: number } => {
  const percent = Math.round(chance * 100);
  return {
    answer: percent >= surePercent ? "dashboard.find_sure" : "dashboard.find_possible",
    percent,
    width: Math.round(widthMetres * 100),
  };
};

export type ReviewKind = "Approve" | "Reject" | "CantTell";

export interface Decision {
  number: number;
  kind: ReviewKind;
}

export const reviewsPath = "/admin/reviews";
export const notHeld = "reviews.not_held";
export const keepEvery = 120_000;

export const decided: Record<ReviewKind, TextKey> = {
  Approve: "dashboard.review_approved",
  Reject: "dashboard.review_rejected",
  CantTell: "dashboard.review_unclear",
};
