import { useQuery } from "@tanstack/react-query";
import type { MarkingChoices } from "@/features/marking/marking.ts";
import { readEvidence } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";

export interface Average {
  value: number;
  lowest: number;
  highest: number;
}

export interface Share extends Average {
  right: number;
  total: number;
}

export interface Score {
  pictures: number;
  found: Share | null;
  right: Share | null;
  enough: boolean;
}

export interface NamedScore extends Score {
  name: string;
}

export interface OtherModel {
  name: string;
  seconds: number;
  total: Average | null;
  found: Share | null;
  right: Share | null;
}

export interface ModelFacts {
  name: string;
  licence: string;
  seconds: number;
  set: { number: number; missing: string[] };
  scores: {
    total: Average | null;
    all: Score;
    types: NamedScore[];
    conditions: NamedScore[];
    mistaken: { name: string; times: number }[];
  };
  comparison: { reason: string; sure: boolean; others: OtherModel[] };
}

export interface Fault {
  code: string;
  condition: string | null;
}

export interface Model {
  number: number;
  broughtAt: string;
  facts: ModelFacts;
  faults: Fault[];
}

export interface LiveModel {
  number: number | null;
  canReturn: boolean;
  before: number | null;
}

export interface SideCount {
  name: string;
  learning: number;
  tuning: number;
  hidden: number;
}

export interface PictureSet {
  number: number;
  madeAt: string;
  left: number;
  counts: { pictures: SideCount; empty: SideCount };
  rare: string[];
}

export const modelsPath = "/admin/models";
export const setsPath = "/admin/training/sets";
export const packageKinds = [".zip", "application/zip"];
export const modelsKey = ["evidence", "models"];
export const setsKey = ["evidence", "training", "sets"];

const thousand = 1000;

export const useLiveModel = () =>
  useQuery({
    queryKey: [...modelsKey, "live"],
    queryFn: () => readEvidence<LiveModel>(`${modelsPath}/live`),
  });

export function useNames() {
  const { language } = useTexts();
  const { data } = useQuery({
    queryKey: ["evidence", "model-names"],
    queryFn: () => readEvidence<MarkingChoices>(`${modelsPath}/names`),
    staleTime: Number.POSITIVE_INFINITY,
  });
  const things = [...(data?.dangers ?? []), ...(data?.lookalikes ?? [])];
  const conditions = Object.entries({
    light: data?.lights,
    weather: data?.weathers,
    hindrance: data?.hindrances,
  }).flatMap(([kind, choices]) =>
    (choices ?? []).map((choice) => ({ ...choice, key: `${kind}.${choice.key}` })),
  );
  const known = new Map(
    [...things, ...conditions].map(({ key, texts }) => [key, (texts[language] ?? texts.en)?.name ?? key]),
  );

  return (key: string) => known.get(key) ?? known.get(key.slice(key.indexOf(".") + 1)) ?? key;
}

export function useNumbers() {
  const { write, language } = useTexts();
  const share = new Intl.NumberFormat(language, { style: "percent", maximumFractionDigits: 1 });
  const whole = new Intl.NumberFormat(language, { maximumFractionDigits: 0 });
  const list = new Intl.ListFormat(language);

  return {
    showScore: (score: Average | null) =>
      score
        ? write("dashboard.score_range", {
            value: share.format(score.value),
            lowest: share.format(score.lowest),
            highest: share.format(score.highest),
          })
        : write("dashboard.no_score"),
    showTime: (seconds: number) =>
      write("dashboard.milliseconds", { count: whole.format(seconds * thousand) }),
    showCount: (count: number) => whole.format(count),
    showList: (names: string[]) => list.format(names),
  };
}
