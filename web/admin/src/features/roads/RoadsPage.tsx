import { useState } from "react";
import { MapView } from "@/shared/map/MapView.tsx";
import { useIsAllowed } from "@/shared/permissions.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, type Column, Loaded, Moment, Notice, Page, Table } from "@/shared/ui/basics.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  type RoadLine,
  removeRoad,
  roadsKey,
  type Taught,
  useKnownLines,
  useRoadLines,
  useRoadNames,
} from "./roads.ts";
import { TeachRoads } from "./TeachRoads.tsx";

export function RoadsPage() {
  const { write } = useTexts();
  const lines = useRoadLines();
  const canChange = useIsAllowed("roads.change");
  const canRide = useIsAllowed("rides.record");
  const [isTeaching, setIsTeaching] = useState(false);
  const [taught, setTaught] = useState<Taught>();

  function start() {
    setTaught(undefined);
    setIsTeaching(true);
  }

  function finish(result: Taught) {
    setTaught(result);
    setIsTeaching(false);
  }

  return (
    <Page title={write("dashboard.roads")}>
      <p className="help">{write("dashboard.roads_help")}</p>
      {taught && (
        <Notice tone="good">
          {write("dashboard.road_taught", { added: taught.newLines, better: taught.betterLines })}
        </Notice>
      )}
      <Loaded query={lines}>
        {(known) =>
          isTeaching ? (
            <TeachRoads known={known} onDone={finish} onCancel={() => setIsTeaching(false)} />
          ) : (
            <>
              {canChange && canRide && (
                <div className="actions">
                  <Button onClick={start}>{write("dashboard.road_teach")}</Button>
                </div>
              )}
              <KnownRoads lines={known} canChange={canChange} />
            </>
          )
        }
      </Loaded>
    </Page>
  );
}

function KnownRoads({ lines, canChange }: { lines: RoadLine[]; canChange: boolean }) {
  const { write } = useTexts();
  const { nameRoad } = useRoadNames();
  const change = useChange(roadsKey);
  const [chosen, setChosen] = useState<string>();
  const shown = useKnownLines(lines, chosen);
  const start = lines.find(({ id }) => id === chosen)?.points[0];
  const columns: Column<RoadLine>[] = [
    { title: "dashboard.road", show: nameRoad },
    {
      title: "dashboard.road_lanes",
      show: ({ lanes }) => lanes?.count ?? write("dashboard.fact_empty"),
    },
    { title: "dashboard.road_rides", show: ({ rides }) => rides },
    { title: "dashboard.when", show: ({ learnedAt }) => <Moment at={learnedAt} /> },
    {
      title: "dashboard.action",
      show: (line) => (
        <div className="actions">
          <Button look="plain" aria-pressed={line.id === chosen} onClick={() => setChosen(line.id)}>
            {write("dashboard.road_show")}
          </Button>
          {canChange && (
            <ReasonButton
              text="dashboard.road_remove"
              title={`${write("dashboard.road_remove")}: ${nameRoad(line)}`}
              help="dashboard.road_remove_help"
              isDangerous
              send={(reason) => change(() => removeRoad(line, reason))}
            />
          )}
        </div>
      ),
    },
  ];

  return (
    <>
      <MapView points={[]} lines={shown} onLine={setChosen} {...(start && { start })} />
      <Table
        label={write("dashboard.roads")}
        rows={lines}
        columns={columns}
        keyOf={({ id }) => id}
        empty="dashboard.no_road_lines"
      />
    </>
  );
}
