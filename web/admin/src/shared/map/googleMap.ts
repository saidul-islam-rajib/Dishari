import maps from "@config/maps.json";
import theme from "@config/theme.json";
import type { MapAdapter, MapSetUp, ShownMap } from "./adapter.ts";
import { MapProblem } from "./adapter.ts";

declare global {
  interface Window {
    gm_authFailure?: () => void;
    mapIsReady?: () => void;
  }
}

const second = 1000;
const arrow = "M 0 -16 L 9 8 L 0 3 L -9 8 Z";
const quietOpacity = 0.4;

function addScript(key: string, language: string) {
  const script = document.createElement("script");
  script.src = `${maps.google.script}?${new URLSearchParams({
    key,
    language,
    v: maps.google.version,
    loading: "async",
    callback: "mapIsReady",
  })}`;
  script.async = true;

  return new Promise<void>((resolve, reject) => {
    const stop = () => {
      script.remove();
      reject(new MapProblem("dashboard.map_unreachable"));
    };
    const waiting = setTimeout(stop, maps.google.answerWithinSeconds * second);
    script.onerror = () => {
      clearTimeout(waiting);
      stop();
    };
    window.mapIsReady = () => {
      clearTimeout(waiting);
      resolve();
    };
    document.head.append(script);
  });
}

function createLoader() {
  let loading: { key: string; done: Promise<void> } | undefined;

  return async (key: string, language: string) => {
    if (loading && loading.key !== key) {
      throw new MapProblem("dashboard.map_reload");
    }

    loading ??= { key, done: addScript(key, language) };

    try {
      await loading.done;
    } catch (error) {
      loading = undefined;
      throw error;
    }
  };
}

export function createGoogleMap(): MapAdapter {
  const load = createLoader();
  return (setUp) => showGoogleMap(setUp, load);
}

async function showGoogleMap(setUp: MapSetUp, load: ReturnType<typeof createLoader>): Promise<ShownMap> {
  const { element, latitude, longitude, zoom, key, language, onProblem, onChoose, onPlace } = setUp;

  if (!key) {
    throw new MapProblem("dashboard.map_no_key");
  }

  window.gm_authFailure = () => {
    onProblem("dashboard.map_wrong_key");
  };
  await load(key, language);
  const { Map: GoogleMap } = (await google.maps.importLibrary("maps")) as google.maps.MapsLibrary;
  const box = document.createElement("div");
  box.className = "google-map";
  element.append(box);
  const map = new GoogleMap(box, { center: { lat: latitude, lng: longitude }, zoom });
  const drawArrow = (direction: number): google.maps.Symbol => ({
    path: arrow,
    rotation: direction,
    fillColor: theme.light.main,
    fillOpacity: 1,
    strokeWeight: 1,
  });
  map.data.setStyle((feature) => ({
    ...(typeof feature.getProperty("direction") === "number" && {
      icon: drawArrow(Number(feature.getProperty("direction"))),
    }),
    title: String(feature.getProperty("title")),
    opacity: feature.getProperty("look") === "quiet" ? quietOpacity : 1,
    zIndex: feature.getProperty("look") === "pin" ? 1 : 0,
  }));
  map.data.addListener("click", ({ feature }: google.maps.Data.MouseEvent) =>
    onChoose(String(feature.getId())),
  );
  map.addListener("click", ({ latLng }: google.maps.MapMouseEvent) => {
    if (latLng) {
      onPlace({ latitude: latLng.lat(), longitude: latLng.lng() });
    }
  });

  return {
    showPoints: (points) => {
      map.data.forEach((feature) => {
        map.data.remove(feature);
      });
      map.data.addGeoJson({
        type: "FeatureCollection",
        features: points.map((point) => ({
          type: "Feature",
          id: point.id,
          properties: { title: point.title, look: point.look, direction: point.direction },
          geometry: { type: "Point", coordinates: [point.longitude, point.latitude] },
        })),
      });
    },
    remove: () => box.remove(),
  };
}
