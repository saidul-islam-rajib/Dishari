import { describe, expect, it } from "vitest";
import { boxBetween, growBox, isLargeEnough, moveBox } from "./boxes.ts";

const box = { left: 0.4, top: 0.4, width: 0.2, height: 0.1 };

describe("boxes in a picture", () => {
  it("are the same from whichever corner they are drawn", () => {
    const expected = { left: 0.1, top: 0.2, width: 0.3, height: 0.4 };
    expect(boxBetween([0.1, 0.2], [0.4, 0.6])).toEqual(expected);
    expect(boxBetween([0.4, 0.6], [0.1, 0.2])).toEqual(expected);
    expect(boxBetween([0.4, 0.2], [0.1, 0.6])).toEqual(expected);
  });

  it("never leave the picture", () => {
    expect(boxBetween([-1, 0.5], [2, 3])).toEqual({ left: 0, top: 0.5, width: 1, height: 0.5 });
    expect(moveBox(box, 5, -5)).toEqual({ ...box, left: 0.8, top: 0 });
    expect(growBox(box, 5, 5, 0.01)).toEqual({ ...box, width: 0.6, height: 0.6 });
  });

  it("never become smaller than a person can see", () => {
    expect(growBox(box, -5, -5, 0.01)).toEqual({ ...box, width: 0.01, height: 0.01 });
    expect(isLargeEnough({ ...box, width: 0.001 }, 0.01)).toBe(false);
    expect(isLargeEnough(box, 0.01)).toBe(true);
  });
});
