export interface Box {
  left: number;
  top: number;
  width: number;
  height: number;
}

const kept = 10_000;
const whole = 1;

const round = (value: number) => Math.round(value * kept) / kept;
const limit = (value: number, least: number, most: number) => Math.min(Math.max(value, least), most);

export function boxBetween(from: [number, number], to: [number, number]): Box {
  const [x, y] = from.map((value) => limit(value, 0, whole)) as [number, number];
  const [otherX, otherY] = to.map((value) => limit(value, 0, whole)) as [number, number];
  const left = round(Math.min(x, otherX));
  const top = round(Math.min(y, otherY));
  return {
    left,
    top,
    width: round(Math.max(x, otherX) - left),
    height: round(Math.max(y, otherY) - top),
  };
}

export const moveBox = (box: Box, right: number, down: number): Box => ({
  ...box,
  left: round(limit(box.left + right, 0, whole - box.width)),
  top: round(limit(box.top + down, 0, whole - box.height)),
});

export const growBox = (box: Box, right: number, down: number, smallest: number): Box => ({
  ...box,
  width: round(limit(box.width + right, smallest, whole - box.left)),
  height: round(limit(box.height + down, smallest, whole - box.top)),
});

export const isLargeEnough = ({ width, height }: Box, smallest: number) =>
  width >= smallest && height >= smallest;
