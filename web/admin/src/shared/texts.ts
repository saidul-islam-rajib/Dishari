import branding from "@config/branding.json";
import type english from "@config/languages/en.json";
import i18next from "i18next";
import { initReactI18next, useTranslation } from "react-i18next";

export type TextKey = keyof typeof english;
export type TextValues = Record<string, unknown>;
export type Write = (key: TextKey, values?: TextValues) => string;

const defaultLanguage = "en";
const chosenLanguage = "language";

const files = import.meta.glob<Record<string, string>>("@config/languages/*.json", {
  eager: true,
  import: "default",
});

const languages = Object.fromEntries(
  Object.entries(files).map(([path, texts]) => [path.replace(/^.*\/(.+)\.json$/, "$1"), texts]),
);

export const texts = i18next.createInstance();

export function startTexts(found: Record<string, Record<string, string>> = languages) {
  const wanted = [
    localStorage.getItem(chosenLanguage),
    ...navigator.languages.map((name) => name.split("-")[0]),
  ];
  texts.on("languageChanged", showLanguage);

  return texts.use(initReactI18next).init({
    lng: wanted.find((name) => name && name in found) ?? defaultLanguage,
    fallbackLng: defaultLanguage,
    resources: Object.fromEntries(
      Object.entries(found).map(([name, translation]) => [name, { translation }]),
    ),
    keySeparator: false,
    nsSeparator: false,
    initAsync: false,
    interpolation: {
      prefix: "{",
      suffix: "}",
      escapeValue: false,
      defaultVariables: { name: branding.name },
    },
  });
}

export const findText = (key: string) => (texts.exists(key) ? (key as TextKey) : undefined);

export function chooseLanguage(language: string) {
  localStorage.setItem(chosenLanguage, language);
  return texts.changeLanguage(language);
}

export function listLanguages() {
  return Object.keys(texts.options.resources ?? {}).map((code) => ({
    code,
    name: new Intl.DisplayNames([code], { type: "language" }).of(code) ?? code,
  }));
}

export function useTexts() {
  const { t, i18n } = useTranslation(undefined, { i18n: texts });
  const write: Write = (key, values) => t(key, values as Record<string, string>);
  return { write, language: i18n.language };
}

export const hasText = (key: string): key is TextKey => texts.exists(key);

export const listTexts = (prefix: string) =>
  Object.keys(texts.getResourceBundle(defaultLanguage, "translation")).filter((key): key is TextKey =>
    key.startsWith(prefix),
  );

function showLanguage(language: string) {
  document.documentElement.lang = language;
  document.documentElement.dir = texts.dir(language);
}
