import dangerTypes from "@config/danger-types.json";
import { describe, expect, it } from "vitest";
import { addIcons, readList, readLucide, toPaths } from "./icons.ts";

const draw = (inside: string) => toPaths(`<svg viewBox="0 0 24 24">${inside}</svg>`);

describe("the one icon file", () => {
  const list = readList();
  const known = { ...list.own, ...list.lucide };

  it("holds every icon as Lucide draws it", () => {
    for (const [name, paths] of Object.entries(list.lucide)) {
      expect(paths, name).toEqual(readLucide(name));
    }
  });

  it("has an icon for every danger, and one for a danger it doesn't know", () => {
    expect(Object.keys(list.dangers)).toEqual(expect.arrayContaining(dangerTypes.map(({ key }) => key)));
    expect(Object.keys(known)).toEqual(
      expect.arrayContaining([
        ...Object.values(list.dangers),
        list.unknownDanger,
        ...Object.values(list.ways),
        list.unknownWay,
        ...Object.values(list.offices),
        list.unknownOffice,
      ]),
    );
  });

  it("gives no name to two drawings", () => {
    expect(Object.keys(list.own).filter((name) => name in list.lucide)).toEqual([]);
  });

  it("adds an icon in its place in the alphabet", () => {
    const { lucide } = addIcons({ ...list, lucide: { x: ["M0 0"] } }, ["check"]);
    expect(Object.keys(lucide)).toEqual(["check", "x"]);
    expect(lucide.check).toEqual(readLucide("check"));
  });

  it("refuses an icon that doesn't exist", () => {
    expect(() => readLucide("no-such-icon")).toThrow();
  });
});

describe("a drawing turned into lines", () => {
  it.each([
    ['<path d="M1 2h3" />', "M1 2h3"],
    ['<circle cx="12" cy="12" r="3" />', "M9 12a3 3 0 1 0 6 0a3 3 0 1 0 -6 0"],
    ['<ellipse cx="12" cy="5" rx="9" ry="3" />', "M3 5a9 3 0 1 0 18 0a9 3 0 1 0 -18 0"],
    ['<line x1="1" x2="5" y1="2" y2="6" />', "M1 2L5 6"],
    ['<polyline points="1 2 3 4 5 6" />', "M1 2 3 4 5 6"],
    ['<polygon points="1 2 3 4 5 6" />', "M1 2 3 4 5 6z"],
    ['<rect width="4" height="2" x="1" y="1" />', "M1 1h4v2h-4v-2z"],
    [
      '<rect width="6" height="6" x="1" y="1" rx="1" />',
      "M2 1h4a1 1 0 0 1 1 1v4a1 1 0 0 1 -1 1h-4a1 1 0 0 1 -1 -1v-4a1 1 0 0 1 1 -1z",
    ],
  ])("draws %s", (shape, path) => {
    expect(draw(shape)).toEqual([path]);
  });

  it("refuses a shape it doesn't know", () => {
    expect(() => draw('<text x="1" />')).toThrow("text");
  });
});
