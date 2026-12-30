import { useQuery } from "@tanstack/react-query";
import { readEvidence, readEvidenceFile } from "@/shared/session.ts";
import type { Box } from "@/shared/ui/boxes.ts";

export interface MarkedBox extends Box {
  type: string;
}

export interface Marking {
  answer: "Seen" | "CantTell";
  boxes: MarkedBox[];
  light: string | null;
  weather: string | null;
  hindrances: string[];
}

export interface TrainingPicture {
  id: string;
  origin: "Team" | "Rider";
  takenAt: string;
  marking: Marking | null;
}

export interface MarkingTurn {
  picture: TrainingPicture | null;
  waiting: number;
}

export interface Disagreement {
  picture: TrainingPicture;
  first: Marking;
  second: Marking;
}

export interface Choice {
  key: string;
  texts: Record<string, { name: string }>;
}

export interface MarkingChoices {
  mostBoxes: number;
  smallestSide: number;
  dangers: Choice[];
  lookalikes: Choice[];
  lights: Choice[];
  weathers: Choice[];
  hindrances: Choice[];
}

export const trainingPath = "/admin/training";
export const notHeld = "training.not_held";
export const disagreementsKey = ["evidence", "training", "disagreements"];
export const keepEvery = 120_000;

export const nothingMarked: Marking = {
  answer: "Seen",
  boxes: [],
  light: null,
  weather: null,
  hindrances: [],
};
export const cantTell: Marking = { ...nothingMarked, answer: "CantTell" };

export const useMarkingChoices = () =>
  useQuery({
    queryKey: ["evidence", "training", "choices"],
    queryFn: () => readEvidence<MarkingChoices>(`${trainingPath}/choices`),
    staleTime: Number.POSITIVE_INFINITY,
  });

export const usePicture = (path: string) =>
  useQuery({
    queryKey: ["evidence", "training", "file", path],
    queryFn: () => readEvidenceFile(`${trainingPath}/${path}/file`),
    gcTime: 0,
    staleTime: Number.POSITIVE_INFINITY,
  });
