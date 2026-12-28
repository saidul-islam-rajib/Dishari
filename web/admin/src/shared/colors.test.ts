import theme from "@config/theme.json";
import { expect, it } from "vitest";
import styles from "@/style.css?raw";
import { showColors } from "./colors.ts";

it("gives the pages every colour they use, from the one theme file", () => {
  showColors();
  const used = [...new Set([...styles.matchAll(/var\(--(\w+)\)/g)].map(([, name]) => name))];

  expect(used.length).toBeGreaterThan(5);
  expect(Object.keys(theme.light)).toEqual(expect.arrayContaining(used));
  expect(Object.keys(theme.dark)).toEqual(Object.keys(theme.light));
  expect(styles).not.toMatch(/#[0-9a-f]{3,8}\b/i);
});
