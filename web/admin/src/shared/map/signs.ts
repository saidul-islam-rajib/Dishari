import design from "@config/design.json";
import { dangerIcon, linesOf } from "../ui/icons.ts";

const size = 48;
const corner = 7;
const side = size - 2 * corner;
const inside = 0.8;
const start = 14.4;

export function drawSign(type: string, isQuiet: boolean) {
  const { card, soft, warn, onWarn } = design.colors.light;
  const [back, ink] = isQuiet ? [card, soft] : [warn, onWarn];
  const lines = linesOf(dangerIcon(type)).map((line) => `<path d="${line}"/>`);
  const picture = `<svg xmlns="http://www.w3.org/2000/svg" width="${size}" height="${size}" fill="none" stroke="${ink}" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="${corner}" y="${corner}" width="${side}" height="${side}" rx="5" transform="rotate(45 ${size / 2} ${size / 2})" fill="${back}"/><g transform="translate(${start} ${start}) scale(${inside})">${lines.join("")}</g></svg>`;

  return `data:image/svg+xml,${encodeURIComponent(picture)}`;
}
