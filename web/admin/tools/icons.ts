import { readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";

const listFile = join(import.meta.dirname, "../../../config/icons.json");
const drawings = join(import.meta.dirname, "../node_modules/lucide-static/icons");

export interface IconList {
  dangers: Record<string, string>;
  unknownDanger: string;
  ways: Record<string, string>;
  unknownWay: string;
  offices: Record<string, string>;
  unknownOffice: string;
  own: Record<string, string[]>;
  lucide: Record<string, string[]>;
}

export const readList = (): IconList => JSON.parse(readFileSync(listFile, "utf8"));

const arc = (x: number, y: number, rx: number, ry: number) =>
  `M${x - rx} ${y}a${rx} ${ry} 0 1 0 ${2 * rx} 0a${rx} ${ry} 0 1 0 ${-2 * rx} 0`;

const points = (text: string) => `M${text.trim().split(/\s+/).join(" ")}`;

type Attributes = Record<string, string>;
const at = (attributes: Attributes, name: string) => Number(attributes[name] ?? 0);

const shapes: Record<string, (attributes: Attributes) => string> = {
  path: ({ d = "" }) => d,
  circle: (own) => arc(at(own, "cx"), at(own, "cy"), at(own, "r"), at(own, "r")),
  ellipse: (own) => arc(at(own, "cx"), at(own, "cy"), at(own, "rx"), at(own, "ry")),
  line: (own) => `M${at(own, "x1")} ${at(own, "y1")}L${at(own, "x2")} ${at(own, "y2")}`,
  polyline: (own) => points(own.points ?? ""),
  polygon: (own) => `${points(own.points ?? "")}z`,
  rect: (own) => {
    const [x, y, width, height] = [at(own, "x"), at(own, "y"), at(own, "width"), at(own, "height")];
    const r = Math.min(at(own, "rx") || at(own, "ry"), width / 2, height / 2);
    const [across, down] = [width - 2 * r, height - 2 * r];
    const turn = (dx: number, dy: number) => (r > 0 ? `a${r} ${r} 0 0 1 ${dx} ${dy}` : "");
    return `M${x + r} ${y}h${across}${turn(r, r)}v${down}${turn(-r, r)}h${-across}${turn(-r, -r)}v${-down}${turn(r, -r)}z`;
  },
};

export function toPaths(svg: string): string[] {
  const inside = svg.slice(svg.indexOf(">", svg.indexOf("<svg")) + 1, svg.lastIndexOf("</svg>"));

  return [...inside.matchAll(/<([a-z]+)([^>]*?)\/?>/g)].map(([, name = "", text = ""]) => {
    const shape = shapes[name];

    if (!shape) {
      throw new Error(`A ${name} can't be drawn yet.`);
    }

    return shape(
      Object.fromEntries([...text.matchAll(/([\w-]+)="([^"]*)"/g)].map(([, key, value]) => [key, value])),
    );
  });
}

export const readLucide = (name: string) => toPaths(readFileSync(join(drawings, `${name}.svg`), "utf8"));

export function addIcons(list: IconList, names: string[]): IconList {
  const lucide = { ...list.lucide, ...Object.fromEntries(names.map((name) => [name, readLucide(name)])) };
  return {
    ...list,
    lucide: Object.fromEntries(Object.entries(lucide).sort(([first], [second]) => (first < second ? -1 : 1))),
  };
}

export const writeList = (list: IconList) => writeFileSync(listFile, `${JSON.stringify(list, null, 2)}\n`);
