import { useQuery } from "@tanstack/react-query";
import { useMemo, useState } from "react";
import type { MapLine } from "@/shared/map/adapter.ts";
import { MapView } from "@/shared/map/MapView.tsx";
import { type RideRoute, readOwnRide, useOwnRides } from "@/shared/ownRides.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, showMoment } from "@/shared/ui/basics.tsx";
import { Chooser, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Card, Empty, Help } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { type RoadLine, roadsKey, type Taught, teachRoads, useKnownLines } from "./roads.ts";
import {
  cutAt,
  joinWithBefore,
  laneCounts,
  lanesOf,
  roadHeights,
  roadKinds,
  type Stretch,
  toLessons,
  wholeRide,
  withLanes,
} from "./stretches.ts";

interface TeachRoadsProps {
  known: RoadLine[];
  onDone: (taught: Taught) => void;
  onCancel: () => void;
}

export function TeachRoads({ known, onDone, onCancel }: TeachRoadsProps) {
  const { write } = useTexts();
  const rides = useOwnRides();
  const [chosen, setChosen] = useState("");
  const route = useQuery({
    queryKey: ["evidence", "own-ride", chosen],
    queryFn: () => readOwnRide(chosen),
    enabled: chosen !== "",
  });

  return (
    <>
      <h2>{write("dashboard.road_teach")}</h2>
      <Help>{write("dashboard.road_teach_help")}</Help>
      <Loaded query={rides}>
        {({ items }) =>
          items.length === 0 ? (
            <Empty>{write("dashboard.road_no_rides")}</Empty>
          ) : (
            <Chooser
              label={write("dashboard.road_ride")}
              value={chosen}
              onChoose={setChosen}
              choices={[
                { value: "", label: write("dashboard.road_ride_choose") },
                ...items.map(({ id, startedAt }) => ({
                  value: id,
                  label: write("dashboard.film_route_ride", { at: showMoment(startedAt, write) }),
                })),
              ]}
            />
          )
        }
      </Loaded>
      {chosen === "" ? (
        <Button look="plain" onClick={onCancel}>
          {write("dashboard.cancel")}
        </Button>
      ) : (
        <Loaded query={route}>
          {(ride) => <Lesson key={ride.id} ride={ride} known={known} onDone={onDone} onCancel={onCancel} />}
        </Loaded>
      )}
    </>
  );
}

function Lesson({ ride, known, onDone, onCancel }: TeachRoadsProps & { ride: RideRoute }) {
  const { write } = useTexts();
  const change = useChange(roadsKey);
  const [ids] = useState(() => new Map<number, string>());
  const [stretches, setStretches] = useState(() => wholeRide(ride.points));
  const knownLines = useKnownLines(known);
  const lines = useMemo<MapLine[]>(
    () => [
      ...knownLines,
      ...stretches.map(({ from, to, road }, index) => ({
        id: `stretch-${from}`,
        points: ride.points.slice(from, to + 1),
        title: write("dashboard.road_stretch", { number: index + 1 }),
        look: road ? ("chosen" as const) : ("quiet" as const),
      })),
    ],
    [knownLines, stretches, ride.points, write],
  );
  const cuts = useMemo(
    () =>
      stretches.flatMap(({ from }, index) => {
        const point = ride.points[from];
        const title = write("dashboard.road_stretch", { number: index + 1 });
        return point
          ? [
              {
                id: `cut-${from}`,
                latitude: point.latitude,
                longitude: point.longitude,
                title,
                look: "pin" as const,
              },
            ]
          : [];
      }),
    [stretches, ride.points, write],
  );
  const start = useMemo(() => {
    const { latitude, longitude } = ride.points[0] ?? {};
    return latitude === undefined || longitude === undefined ? undefined : { latitude, longitude };
  }, [ride.points]);

  const update = (index: number, more: Partial<Stretch>) =>
    setStretches(stretches.map((stretch, at) => (at === index ? { ...stretch, ...more } : stretch)));

  function findId(lesson: number) {
    const id = ids.get(lesson) ?? crypto.randomUUID();
    ids.set(lesson, id);
    return id;
  }

  async function send({ reason }: FormValues) {
    await change(async () =>
      onDone(await teachRoads(toLessons(stretches, ride.points), findId, reason ?? "")),
    );
  }

  return (
    <>
      <MapView
        points={cuts}
        lines={lines}
        onPlace={(place) => setStretches(cutAt(stretches, ride.points, place))}
        {...(start && { start })}
      />
      {stretches.map(({ from, road, height, lanes, lane }, index) => {
        const name = write("dashboard.road_stretch", { number: index + 1 });
        return (
          <Card key={from} title={name}>
            <Chooser
              label={write("dashboard.road")}
              value={road ?? ""}
              onChoose={(value) => update(index, { road: roadKinds.find((kind) => kind === value) ?? null })}
              choices={[
                ...roadKinds.map((kind) => ({ value: kind, label: write(`dashboard.road.${kind}`) })),
                { value: "", label: write("dashboard.road_skip") },
              ]}
            />
            {road && (
              <Chooser
                label={write("dashboard.height")}
                value={height}
                onChoose={(value) =>
                  update(index, { height: roadHeights.find((level) => level === value) ?? "Ground" })
                }
                choices={roadHeights.map((level) => ({
                  value: level,
                  label: write(`dashboard.height.${level}`),
                }))}
              />
            )}
            {road && (
              <Chooser
                label={write("dashboard.road_lanes")}
                value={lanes?.toString() ?? ""}
                onChoose={(value) => update(index, withLanes(Number(value) || null))}
                choices={[
                  { value: "", label: write("dashboard.road_lanes_unknown") },
                  ...laneCounts.map((count) => ({ value: count.toString(), label: count.toString() })),
                ]}
              />
            )}
            {road && lanes && (
              <Chooser
                label={write("dashboard.road_lane_kept")}
                value={lane?.toString() ?? ""}
                onChoose={(value) => update(index, { lane: Number(value) || null })}
                choices={[
                  { value: "", label: write("dashboard.road_lane_unsure") },
                  ...lanesOf(lanes).map((number) => ({
                    value: number.toString(),
                    label: write("dashboard.road_lane_number", { number }),
                  })),
                ]}
              />
            )}
            {index > 0 && (
              <Button look="plain" onClick={() => setStretches(joinWithBefore(stretches, index))}>
                {write("dashboard.road_join")}
              </Button>
            )}
          </Card>
        );
      })}
      <Form action="dashboard.road_send" send={send} onCancel={onCancel}>
        <ReasonField />
      </Form>
    </>
  );
}
