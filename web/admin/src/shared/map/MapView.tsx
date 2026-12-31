import { useEffect, useRef, useState } from "react";
import { usePublicSettings } from "../publicSettings.ts";
import { type TextKey, useTexts } from "../texts.ts";
import { Button } from "../ui/basics.tsx";
import { Actions, Help } from "../ui/layout.tsx";
import { Loaded } from "../ui/states.tsx";
import {
  type MapActions,
  type MapAdapter,
  type MapLine,
  type MapPlace,
  type MapPoint,
  MapProblem,
  type MapSetUp,
  type ShownMap,
} from "./adapter.ts";
import { createGoogleMap } from "./googleMap.ts";
import { showTestMap } from "./testMap.ts";

export type MapAdapters = Record<string, MapAdapter>;

export const createMapAdapters = (): MapAdapters => ({ google: createGoogleMap(), test: showTestMap });

const builtIn = createMapAdapters();

const showUnknownMap: MapAdapter = () => Promise.reject(new MapProblem("dashboard.map_unknown"));

interface MapViewProps {
  onChoose?: MapActions["onChoose"] | undefined;
  onLine?: MapActions["onLine"] | undefined;
  onPlace?: MapActions["onPlace"] | undefined;
  points: MapPoint[];
  lines?: MapLine[];
  adapters?: MapAdapters;
  start?: MapPlace;
}

const closeZoom = 17;

const noLines: MapLine[] = [];

const ignore = () => {};

export function MapView({
  points,
  lines = noLines,
  onChoose = ignore,
  onLine = ignore,
  onPlace = ignore,
  adapters = builtIn,
  start,
}: MapViewProps) {
  const [tries, setTries] = useState(0);
  const settings = usePublicSettings();

  return (
    <Loaded query={settings}>
      {(values) => (
        <ChosenMap
          key={tries}
          onRetry={() => setTries(tries + 1)}
          points={points}
          lines={lines}
          onChoose={onChoose}
          onLine={onLine}
          onPlace={onPlace}
          showMap={adapters[values["maps.provider"] ?? ""] ?? showUnknownMap}
          mapKey={values["maps.google_browser_key"] ?? ""}
          latitude={start?.latitude ?? Number(values["maps.start_latitude"])}
          longitude={start?.longitude ?? Number(values["maps.start_longitude"])}
          zoom={start ? closeZoom : Number(values["maps.start_zoom"])}
        />
      )}
    </Loaded>
  );
}

interface ChosenMapProps extends MapActions {
  onRetry: () => void;
  points: MapPoint[];
  lines: MapLine[];
  showMap: MapAdapter;
  mapKey: string;
  latitude: number;
  longitude: number;
  zoom: number;
}

function ChosenMap(props: ChosenMapProps) {
  const { onRetry, points, lines, showMap, mapKey, latitude, longitude, zoom } = props;
  const { write, language } = useTexts();
  const box = useRef<HTMLDivElement>(null);
  const actions = useRef<MapActions>(props);
  const [problem, setProblem] = useState<TextKey>();
  const [shown, setShown] = useState<ShownMap>();
  const title = write("dashboard.test_map", { latitude, longitude });

  useEffect(() => {
    actions.current = props;
  });

  useEffect(() => {
    const element = box.current;
    let isOver = false;
    let current: ShownMap | undefined;

    if (!element) {
      return;
    }

    const setUp: Omit<MapSetUp, "onProblem"> = {
      element,
      latitude,
      longitude,
      zoom,
      key: mapKey,
      language,
      title,
      onChoose: (id) => actions.current.onChoose(id),
      onLine: (id) => actions.current.onLine(id),
      onPlace: (place) => actions.current.onPlace(place),
    };

    function use(map: ShownMap) {
      current?.remove();

      if (isOver) {
        map.remove();
        return;
      }

      current = map;
      setShown(map);
    }

    async function replace(text: TextKey) {
      if (!isOver) {
        setProblem(text);
        use(await showTestMap({ ...setUp, onProblem: () => {} }));
      }
    }

    async function start() {
      try {
        use(await showMap({ ...setUp, onProblem: replace }));
      } catch (error) {
        await replace(error instanceof MapProblem ? error.text : "dashboard.map_unreachable");
      }
    }

    setProblem(undefined);
    void start();

    return () => {
      isOver = true;
      current?.remove();
    };
  }, [showMap, mapKey, latitude, longitude, zoom, language, title]);

  useEffect(() => shown?.showLines(lines), [shown, lines]);

  useEffect(() => shown?.showPoints(points), [shown, points]);

  return (
    <>
      <section ref={box} className="map" aria-label={write("dashboard.map")} />
      {problem && (
        <Actions>
          <Help role="status">{write(problem)}</Help>
          <Button look="plain" onClick={onRetry}>
            {write("dashboard.try_again")}
          </Button>
        </Actions>
      )}
    </>
  );
}
