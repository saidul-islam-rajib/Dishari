import { useQuery } from "@tanstack/react-query";
import { read } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";

export interface SettingRules {
  kind: "Switch" | "WholeNumber" | "Number" | "Text" | "Choice";
  minimum: number | null;
  maximum: number | null;
  maximumLength: number | null;
  choices: string[] | null;
}

export interface Setting {
  key: string;
  service: string;
  rules: SettingRules;
  value: string;
  defaultValue: string;
  texts: Record<string, { name: string; help: string }>;
  version: number;
  changedAt: string;
}

export const settingsKey = ["settings"];
export const historyKey = (key: string) => ["settings", key, "history"];

const refreshEvery = 30_000;

export const useSettings = () =>
  useQuery({
    queryKey: settingsKey,
    queryFn: () => read<Setting[]>("/admin/settings"),
    refetchInterval: refreshEvery,
  });

export function useSettingTexts() {
  const { write, language } = useTexts();
  const describeSetting = ({ key, texts }: Pick<Setting, "key" | "texts">) =>
    texts[language] ?? texts.en ?? { name: key, help: "" };
  const showValue = ({ kind }: SettingRules, value: string) =>
    kind === "Switch" ? write(value === "true" ? "dashboard.on" : "dashboard.off") : value;

  return { describeSetting, showValue };
}
