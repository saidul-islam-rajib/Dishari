import { useQuery } from "@tanstack/react-query";
import { callEvidence, readEvidence } from "@/shared/session.ts";
import { type Choice, trainingPath } from "./marking.ts";

export type GuideGroup = "Danger" | "Lookalike" | "Ignored";

export interface GuideKind {
  key: string;
  group: GuideGroup;
  names: Choice["texts"];
  texts: Record<string, { about: string }>;
  word: { source: string; text: string } | null;
}

export interface SizeLevel extends Choice {
  fromDepthMm: number;
  fromWidthMm: number;
}

export interface GuideSource extends Choice {
  link: string;
}

export interface PictureGuide {
  guide: {
    sources: GuideSource[];
    sizes: { source: string; levels: SizeLevel[] };
    kinds: GuideKind[];
  };
  examples: { kind: string; pictureId: string }[];
}

export const guideGroups: GuideGroup[] = ["Danger", "Lookalike", "Ignored"];
export const guideKey = ["evidence", "training", "guide"];
export const settleMarks = "pictures.settle";

export const useGuide = () =>
  useQuery({
    queryKey: guideKey,
    queryFn: () => readEvidence<PictureGuide>(`${trainingPath}/guide`),
  });

export const changeExample = (kind: string, pictureId: string, isShown: boolean) =>
  callEvidence("PUT", `${trainingPath}/guide/examples`, { kind, pictureId, isShown });
