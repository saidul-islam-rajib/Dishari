import type { MapAdapter, MapPlace } from "./adapter.ts";
import { drawSign } from "./signs.ts";

const namespace = "http://www.w3.org/2000/svg";
const size = 100;
const lines = 10;
const pointRadius = 1.5;
const signSize = 5;
const arrowLength = 8;
const wholeWorld = 360;

function draw<Name extends keyof SVGElementTagNameMap>(name: Name, values: Record<string, string | number>) {
  const shape = document.createElementNS(namespace, name);

  for (const [key, value] of Object.entries(values)) {
    shape.setAttribute(key, String(value));
  }

  return shape;
}

export const showTestMap: MapAdapter = async ({
  element,
  latitude,
  longitude,
  zoom,
  title,
  onChoose,
  onLine,
  onPlace,
}) => {
  const picture = draw("svg", {
    viewBox: `0 0 ${size} ${size}`,
    role: "img",
    "aria-label": title,
    class: "test-map",
  });
  const roads = draw("g", { class: "roads" });
  const layer = draw("g", { class: "points" });

  for (let line = 1; line < lines; line += 1) {
    const at = (line * size) / lines;
    picture.append(
      draw("line", { x1: at, x2: at, y1: 0, y2: size }),
      draw("line", { x1: 0, x2: size, y1: at, y2: at }),
    );
  }

  const degrees = wholeWorld / 2 ** (zoom - 1);
  const place = (point: MapPlace) => ({
    cx: size / 2 + ((point.longitude - longitude) / degrees) * size,
    cy: size / 2 - ((point.latitude - latitude) / degrees) * size,
  });
  picture.addEventListener("click", (event) => {
    const target = event.target as Element;
    const chosen = target.closest<SVGElement>(".points [data-id]")?.dataset.id;
    const line = target.closest("polyline")?.dataset.id;

    if (chosen) {
      onChoose(chosen);
      return;
    }

    if (line) {
      onLine(line);
    }

    const { left, top, width, height } = picture.getBoundingClientRect();
    const side = Math.min(width, height);
    onPlace({
      latitude: latitude - ((event.clientY - top - height / 2) / side) * degrees,
      longitude: longitude + ((event.clientX - left - width / 2) / side) * degrees,
    });
  });
  picture.append(roads, layer);
  element.append(picture);

  const addTitle = (shape: SVGElement, text: string) => {
    const name = draw("title", {});
    name.textContent = text;
    shape.append(name);
  };

  return {
    showLines: (shown) =>
      roads.replaceChildren(
        ...shown.map(({ id, points, title: text, look }) => {
          const shape = draw("polyline", {
            points: points
              .map(place)
              .map(({ cx, cy }) => `${cx},${cy}`)
              .join(" "),
            class: look,
            "data-id": id,
          });
          addTitle(shape, text);
          return shape;
        }),
      ),
    showPoints: (points) =>
      layer.replaceChildren(
        ...points.flatMap((point) => {
          const { cx, cy } = place(point);
          const shape = draw("g", { class: point.look, "data-id": point.id });
          shape.append(
            point.type && point.look !== "pin"
              ? draw("image", {
                  href: drawSign(point.type, point.look === "quiet"),
                  x: cx - signSize / 2,
                  y: cy - signSize / 2,
                  width: signSize,
                  height: signSize,
                })
              : draw("circle", { cx, cy, r: pointRadius }),
          );
          addTitle(shape, point.title);

          if (typeof point.direction !== "number") {
            return [shape];
          }

          const arrow = draw("line", {
            x1: cx,
            y1: cy,
            x2: cx,
            y2: cy - arrowLength,
            transform: `rotate(${point.direction} ${cx} ${cy})`,
            class: "arrow",
          });
          return [arrow, shape];
        }),
      ),
    remove: () => picture.remove(),
  };
};
