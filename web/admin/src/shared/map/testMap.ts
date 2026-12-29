import type { MapAdapter, MapPoint } from "./adapter.ts";

const namespace = "http://www.w3.org/2000/svg";
const size = 100;
const lines = 10;
const pointRadius = 1.5;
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
  onPlace,
}) => {
  const picture = draw("svg", {
    viewBox: `0 0 ${size} ${size}`,
    role: "img",
    "aria-label": title,
    class: "test-map",
  });
  const layer = draw("g", { class: "points" });

  for (let line = 1; line < lines; line += 1) {
    const at = (line * size) / lines;
    picture.append(
      draw("line", { x1: at, x2: at, y1: 0, y2: size }),
      draw("line", { x1: 0, x2: size, y1: at, y2: at }),
    );
  }

  const degrees = wholeWorld / 2 ** (zoom - 1);
  const place = (point: MapPoint) => ({
    cx: size / 2 + ((point.longitude - longitude) / degrees) * size,
    cy: size / 2 - ((point.latitude - latitude) / degrees) * size,
  });
  picture.addEventListener("click", (event) => {
    const chosen = (event.target as Element).closest("circle")?.dataset.id;

    if (chosen) {
      onChoose(chosen);
      return;
    }

    const { left, top, width, height } = picture.getBoundingClientRect();
    const side = Math.min(width, height);
    onPlace({
      latitude: latitude - ((event.clientY - top - height / 2) / side) * degrees,
      longitude: longitude + ((event.clientX - left - width / 2) / side) * degrees,
    });
  });
  picture.append(layer);
  element.append(picture);

  return {
    showPoints: (points) =>
      layer.replaceChildren(
        ...points.flatMap((point) => {
          const circle = draw("circle", {
            ...place(point),
            r: pointRadius,
            class: point.look,
            "data-id": point.id,
          });
          const name = draw("title", {});
          name.textContent = point.title;
          circle.append(name);

          if (typeof point.direction !== "number") {
            return [circle];
          }

          const { cx, cy } = place(point);
          const arrow = draw("line", {
            x1: cx,
            y1: cy,
            x2: cx,
            y2: cy - arrowLength,
            transform: `rotate(${point.direction} ${cx} ${cy})`,
            class: "arrow",
          });
          return [arrow, circle];
        }),
      ),
    remove: () => picture.remove(),
  };
};
