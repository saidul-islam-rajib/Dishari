import { useState } from "react";
import { MapView } from "@/shared/map/MapView.tsx";
import { useIsAllowed } from "@/shared/permissions.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, type Column, Moment, Notice, Page, Table } from "@/shared/ui/basics.tsx";
import { Field } from "@/shared/ui/form.tsx";
import { Actions, Help } from "@/shared/ui/layout.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  type LaneScore,
  type RoadLine,
  readLaneShares,
  removeRoad,
  renameRoad,
  roadsKey,
  type Taught,
  useKnownLines,
  useLaneScore,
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
    <Page title={write("dashboard.roads")} help={write("dashboard.roads_help")}>
      {taught && (
        <Notice tone="good">
          {write("dashboard.road_taught", { added: taught.newLines, better: taught.betterLines })}
          <LaneShares title="dashboard.lane_this_ride" score={taught.lane} />
        </Notice>
      )}
      <Loaded query={lines}>
        {(known) =>
          isTeaching ? (
            <TeachRoads known={known} onDone={finish} onCancel={() => setIsTeaching(false)} />
          ) : (
            <>
              {canChange && canRide && (
                <Actions>
                  <Button onClick={start}>{write("dashboard.road_teach")}</Button>
                </Actions>
              )}
              <LaneTotals />
              <KnownRoads lines={known} canChange={canChange} />
            </>
          )
        }
      </Loaded>
    </Page>
  );
}

function LaneTotals() {
  const score = useLaneScore();
  return (
    <Loaded query={score}>{(all) => <LaneShares title="dashboard.lane_all_rides" score={all} />}</Loaded>
  );
}

interface LaneSharesProps {
  title: "dashboard.lane_this_ride" | "dashboard.lane_all_rides";
  score: LaneScore;
}

function LaneShares({ title, score }: LaneSharesProps) {
  const { write } = useTexts();
  const shares = readLaneShares(score);
  return shares && <Help>{`${write(title)} ${write("dashboard.lane_shares", shares)}`}</Help>;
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
        <Actions>
          <Button look="plain" aria-pressed={line.id === chosen} onClick={() => setChosen(line.id)}>
            {write("dashboard.road_show")}
          </Button>
          {canChange && (
            <>
              <ReasonButton
                text="dashboard.road_name_change"
                title={write("dashboard.road_name_named", { target: nameRoad(line) })}
                send={(reason, { name = "" }) => change(() => renameRoad(line, name, reason))}
              >
                <Field
                  name="name"
                  label={write("dashboard.road_name")}
                  help={write("dashboard.road_name_help")}
                  value={line.name ?? ""}
                />
              </ReasonButton>
              <ReasonButton
                text="dashboard.road_remove"
                title={`${write("dashboard.road_remove")}: ${nameRoad(line)}`}
                help="dashboard.road_remove_help"
                isDangerous
                send={(reason) => change(() => removeRoad(line, reason))}
              />
            </>
          )}
        </Actions>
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
