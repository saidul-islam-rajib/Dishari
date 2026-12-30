import design from "@config/design.json";

const pixelsInARem = 16;
const rem = (pixels: number) => `${pixels / pixelsInARem}rem`;

export type ColorName = keyof typeof design.colors.light;
export type SpaceName = keyof typeof design.spaces;
export type SizeName = keyof typeof design.sizes;

export const listDesign = (): Record<string, string> => ({
  ...Object.fromEntries(
    (Object.keys(design.colors.light) as ColorName[]).map((name) => [
      name,
      `light-dark(${design.colors.light[name]}, ${design.colors.dark[name]})`,
    ]),
  ),
  ...Object.fromEntries(
    Object.entries(design.sizes).flatMap(([name, { size, line }]) => [
      [`size-${name}`, rem(size)],
      [`line-${name}`, String(line / size)],
    ]),
  ),
  ...Object.fromEntries(Object.entries(design.spaces).map(([name, space]) => [`space-${name}`, rem(space)])),
  ...Object.fromEntries(
    Object.entries(design.corners).map(([name, corner]) => [`corner-${name}`, `${corner}px`]),
  ),
  letters: [design.letters.usual, ...Object.values(design.letters.languages)]
    .map((family) => `"${family}"`)
    .concat(design.letters.others)
    .join(", "),
  touch: rem(design.touch.dashboard),
});

export function showDesign() {
  for (const [name, value] of Object.entries(listDesign())) {
    document.documentElement.style.setProperty(`--${name}`, value);
  }
}
