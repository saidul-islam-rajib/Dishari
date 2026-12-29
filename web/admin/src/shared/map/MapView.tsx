import { useQuery } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { read } from "../session.ts";
import { type TextKey, useTexts } from "../texts.ts";
import { Button, Loaded, Notice } from "../ui/basics.tsx";
import {
  type MapActions,
  type MapAdapter,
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

const refreshEvery = 30_000;

const showUnknownMap: MapAdapter = () => Promise.reject(new MapProblem("dashboard.map_unknown"));

interface MapViewProps {
  onChoose?: MapActions["onChoose"] | undefined;
  onPlace?: MapActions["onPlace"] | undefined;
  points: MapPoint[];
  adapters?: MapAdapters;
  start?: MapPlace;
}

const closeZoom = 17;

const ignore = () => {};

export function MapView({
  points,
  onChoose = ignore,
  onPlace = ignore,
  adapters = builtIn,
  start,
}: MapViewProps) {
  const [tries, setTries] = useState(0);
  const settings = useQuery({
    queryKey: ["public-settings"],
    queryFn: () => read<Record<string, string>>("/settings"),
    refetchInterval: refreshEvery,
  });

  return (
    <Loaded query={settings}>
      {(values) => (
        <ChosenMap
          key={tries}
          onRetry={() => setTries(tries + 1)}
          points={points}
          onChoose={onChoose}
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
  showMap: MapAdapter;
  mapKey: string;
  latitude: number;
  longitude: number;
  zoom: number;
}

function ChosenMap(props: ChosenMapProps) {
  const { onRetry, points, showMap, mapKey, latitude, longitude, zoom } = props;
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

  useEffect(() => shown?.showPoints(points), [shown, points]);

  return (
    <>
      {problem && (
        <Notice tone="bad">
          <p>{write(problem)}</p>
          <Button look="plain" onClick={onRetry}>
            {write("dashboard.try_again")}
          </Button>
        </Notice>
      )}
      <section ref={box} className="map" aria-label={write("dashboard.map")} />
    </>
  );
}
