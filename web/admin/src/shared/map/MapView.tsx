import { useQuery } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { read } from "../session.ts";
import { type TextKey, useTexts } from "../texts.ts";
import { Button, Loaded, Notice, Table } from "../ui/basics.tsx";
import { type MapAdapter, type MapPoint, MapProblem, type MapSetUp, type ShownMap } from "./adapter.ts";
import { createGoogleMap } from "./googleMap.ts";
import { showTestMap } from "./testMap.ts";

export type MapAdapters = Record<string, MapAdapter>;

export const createMapAdapters = (): MapAdapters => ({ google: createGoogleMap(), test: showTestMap });

const builtIn = createMapAdapters();

const refreshEvery = 30_000;

const showUnknownMap: MapAdapter = () => Promise.reject(new MapProblem("dashboard.map_unknown"));

export function MapView({ points, adapters = builtIn }: { points: MapPoint[]; adapters?: MapAdapters }) {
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
          showMap={adapters[values["maps.provider"] ?? ""] ?? showUnknownMap}
          mapKey={values["maps.google_browser_key"] ?? ""}
          latitude={Number(values["maps.start_latitude"])}
          longitude={Number(values["maps.start_longitude"])}
          zoom={Number(values["maps.start_zoom"])}
        />
      )}
    </Loaded>
  );
}

interface ChosenMapProps {
  onRetry: () => void;
  points: MapPoint[];
  showMap: MapAdapter;
  mapKey: string;
  latitude: number;
  longitude: number;
  zoom: number;
}

function ChosenMap({ onRetry, points, showMap, mapKey, latitude, longitude, zoom }: ChosenMapProps) {
  const { write, language } = useTexts();
  const box = useRef<HTMLDivElement>(null);
  const [problem, setProblem] = useState<TextKey>();
  const [shown, setShown] = useState<ShownMap>();
  const title = write("dashboard.test_map", { latitude, longitude });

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
      <Table
        label={write("dashboard.place")}
        rows={points}
        columns={[{ title: "dashboard.place", show: (point) => point.title }]}
        keyOf={(point) => point.id}
        empty="dashboard.map_empty"
      />
    </>
  );
}
