import design from "@config/design.json";
import { describe, expect, it } from "vitest";
import letters from "@/letters.css?raw";
import styles from "@/style.css?raw";
import pageRules from "../../nginx.conf?raw";
import { type ColorName, listDesign, showDesign } from "./design.ts";

const readable = 4.5;

const pairs: [ColorName, ColorName][] = [
  ["ink", "page"],
  ["ink", "card"],
  ["ink", "sunk"],
  ["ink", "mainSoft"],
  ["soft", "page"],
  ["soft", "card"],
  ["soft", "sunk"],
  ["main", "page"],
  ["main", "card"],
  ["main", "sunk"],
  ["main", "mainSoft"],
  ["onMain", "main"],
  ["onDeep", "mainDeep"],
  ["onMainSoft", "mainDeep"],
  ["onWarn", "warn"],
  ["onWarnSoft", "warnSoft"],
  ["bad", "page"],
  ["bad", "card"],
  ["bad", "badSoft"],
  ["onBad", "bad"],
  ["info", "card"],
  ["info", "infoSoft"],
  ["onInfo", "info"],
  ["mapLabel", "mapLand"],
];

function brightness(color: string) {
  const [red = 0, green = 0, blue = 0] = [1, 3, 5].map((start) => {
    const part = Number.parseInt(color.slice(start, start + 2), 16) / 255;
    return part <= 0.04045 ? part / 12.92 : ((part + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
}

function contrast(first: string, second: string) {
  const [dark = 0, light = 0] = [brightness(first), brightness(second)].sort((a, b) => a - b);
  return (light + 0.05) / (dark + 0.05);
}

describe("the one design file", () => {
  it("names the same colours for both looks", () => {
    expect(Object.keys(design.colors.dark)).toEqual(Object.keys(design.colors.light));
  });

  it.each(["light", "dark"] as const)("is readable in the %s look", (look) => {
    const colors = design.colors[look];
    const weak = pairs.filter(([text, back]) => contrast(colors[text], colors[back]) < readable);
    expect(weak).toEqual([]);
  });

  it("gives the pages everything they use", () => {
    showDesign();
    const given = Object.keys(listDesign());
    const used = [...new Set([...styles.matchAll(/var\(--([\w-]+)\)/g)].map(([, name]) => name))];

    expect(used.length).toBeGreaterThan(5);
    expect(given).toEqual(expect.arrayContaining(used));
    expect(document.documentElement.style.getPropertyValue("--space-normal")).toBe("1rem");
    expect(styles).not.toMatch(/#[0-9a-f]{3,8}\b/i);
  });

  it("brings its own letters, and the page rules allow them", () => {
    const families = [design.letters.usual, ...Object.values(design.letters.languages)];

    for (const family of families) {
      expect(letters).toContain(`@fontsource/${family.toLowerCase().replaceAll(" ", "-")}/400.css`);
    }

    expect(listDesign().letters).toContain(`"${design.letters.usual}"`);
    expect(pageRules).toMatch(/font-src 'self'/);
  });

  it("has no text smaller than 14", () => {
    expect(Math.min(...Object.values(design.sizes).map(({ size }) => size))).toBeGreaterThanOrEqual(14);
  });
});
