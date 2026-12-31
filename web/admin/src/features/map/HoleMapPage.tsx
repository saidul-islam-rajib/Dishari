import { useMemo, useState } from "react";
import { useSearchParams } from "react-router";
import { useKnownLines, useRoadLines } from "@/features/roads/roads.ts";
import { addValues } from "@/shared/api.ts";
import type { MapPoint } from "@/shared/map/adapter.ts";
import { MapView } from "@/shared/map/MapView.tsx";
import { useIsAllowed } from "@/shared/permissions.ts";
import { readLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, type Column, Moment, Page, Problems, Table } from "@/shared/ui/basics.tsx";
import { Check, Chooser } from "@/shared/ui/form.tsx";
import { Badge, Filters, Help, TextButton, Toolbar } from "@/shared/ui/layout.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { DangerDialog, type DangerWork } from "./DangerDialog.tsx";
import { DangerEditor } from "./DangerEditor.tsx";
import { DangerHistory } from "./DangerHistory.tsx";
import {
  type Danger,
  type DangerType,
  dangersKey,
  dangersPath,
  states,
  useDangerPoints,
  useDangerTexts,
  useDangerTypes,
} from "./dangers.ts";
import { MergePanel } from "./MergePanel.tsx";
import { emptyPin, pinOf, showPins, usePins } from "./pins.ts";
import { SplitPanel } from "./SplitPanel.tsx";

type Work =
  | { kind: "details"; id: string }
  | { kind: "edit"; danger?: Danger }
  | { kind: "history" | "split"; danger: Danger }
  | { kind: "merge"; danger: Danger; others: string[] };

export function HoleMapPage() {
  const { write } = useTexts();
  const types = useDangerTypes();

  return (
    <Page title={write("dashboard.map")} help={write("dashboard.map_help")}>
      <Loaded query={types}>{(known) => <HoleMap types={known} />}</Loaded>
    </Page>
  );
}

function HoleMap({ types }: { types: DangerType[] }) {
  const { write } = useTexts();
  const { nameType, nameDanger, nameDirection } = useDangerTexts(types);
  const [address, setAddress] = useSearchParams();
  const canChange = useIsAllowed("dangers.change");
  const asked = address.get("danger");
  const [work, setWork] = useState<Work | undefined>(asked ? { kind: "details", id: asked } : undefined);
  const pins = usePins();
  const showsRoads = address.get("roads") === "true";
  const roads = useRoadLines(showsRoads);
  const lines = useKnownLines(showsRoads ? roads.data : undefined);
  const isEditing = work?.kind === "edit" || work?.kind === "split" || work?.kind === "merge";
  const edited = isEditing ? work.danger : undefined;
  const type = address.get("type") ?? "";
  const state = states.find((name) => name === address.get("state")) ?? "Active";
  const filter: Record<string, string> = {
    ...(type && { type }),
    ...(state === "Ended" ? { ended: "true" } : { state }),
  };
  const points = useDangerPoints(
    addValues("", work?.kind === "merge" ? { type: work.danger.details.type, state: "Active" } : filter),
  );
  const dangers = usePaged<Danger>({
    queryKey: [...dangersKey, "list"],
    path: dangersPath,
    filter,
    from: "after",
    idOf: ({ id }) => id,
    load: readLive,
  });
  const merged = work?.kind === "merge" ? work.others : undefined;
  const known = useMemo<MapPoint[]>(
    () =>
      (points.data ?? []).map((point) => ({
        id: point.id,
        latitude: point.latitude,
        longitude: point.longitude,
        title: nameDanger(point.type, point.latitude, point.longitude),
        type: point.type,
        look: merged?.includes(point.id) ? "pin" : point.warns ? "loud" : "quiet",
      })),
    [points.data, nameDanger, merged],
  );

  const shown = useMemo(
    () => [
      ...known.filter(({ id }) => id !== edited?.id),
      ...showPins(pins.pins, write("dashboard.chosen_place")),
    ],
    [known, edited, pins.pins, write],
  );

  function close() {
    setWork(undefined);
    pins.start([]);

    if (asked) {
      choose("danger", "");
    }
  }

  function add() {
    pins.start([emptyPin]);
    setWork({ kind: "edit" });
  }

  function start(kind: DangerWork, danger: Danger) {
    const pin = pinOf(danger.details);
    pins.start(kind === "history" ? [] : kind === "split" ? [pin, emptyPin] : [pin]);
    setWork(kind === "merge" ? { kind, danger, others: [] } : { kind, danger });
  }

  function toggle(id: string) {
    setWork((before) =>
      before?.kind === "merge"
        ? {
            ...before,
            others: before.others.includes(id)
              ? before.others.filter((other) => other !== id)
              : [...before.others, id],
          }
        : before,
    );
  }

  const showDetails = (id: string) => setWork({ kind: "details", id });

  function choose(name: string, value: string) {
    setAddress(
      (before) => {
        const after = new URLSearchParams(before);
        value ? after.set(name, value) : after.delete(name);
        return after;
      },
      { replace: true },
    );
  }

  const columns: Column<Danger>[] = [
    {
      title: "dashboard.danger_type",
      show: ({ id, details: { type: key, place } }) => (
        <TextButton
          label={write("dashboard.details_of", {
            target: nameDanger(key, place.latitude, place.longitude),
          })}
          onClick={() => showDetails(id)}
        >
          {nameType(key)}
        </TextButton>
      ),
    },
    {
      title: "dashboard.warning",
      show: ({ warns }) => (
        <Badge tone={warns ? "warn" : "quiet"}>
          {write(warns ? "dashboard.warns" : "dashboard.warns_not")}
        </Badge>
      ),
    },
    { title: "dashboard.direction", show: ({ details }) => nameDirection(details.direction) },
    {
      title: "dashboard.confirmation",
      show: ({ confirmation }) => write(`dashboard.confirmation.${confirmation}`),
    },
    { title: "dashboard.when", show: ({ changedAt }) => <Moment at={changedAt} /> },
  ];

  return (
    <>
      {!isEditing && (
        <Filters>
          <Chooser
            label={write("dashboard.danger_type")}
            value={type}
            onChoose={(value) => choose("type", value)}
            choices={[
              { value: "", label: write("dashboard.every_type") },
              ...types
                .filter((known) => known.type.placed)
                .map(({ type: { key } }) => ({ value: key, label: nameType(key) })),
            ]}
          />
          <Chooser
            label={write("dashboard.danger_state")}
            value={state}
            onChoose={(value) => choose("state", value)}
            choices={states.map((name) => ({ value: name, label: write(`dashboard.danger_state.${name}`) }))}
          />
        </Filters>
      )}
      <Problems error={points.error ?? (showsRoads ? roads.error : null)} />
      <Toolbar
        end={
          canChange &&
          !isEditing && (
            <Button icon="plus" onClick={add}>
              {write("dashboard.add_danger")}
            </Button>
          )
        }
      >
        <Help role="status">
          {points.data && write("dashboard.dangers_on_map", { count: points.data.length })}
        </Help>
        {!isEditing && (
          <Check
            name="roads"
            label={write("dashboard.roads_on_map")}
            isChecked={showsRoads}
            onChange={(isChecked) => choose("roads", isChecked ? "true" : "")}
          />
        )}
      </Toolbar>
      <MapView
        points={shown}
        lines={lines}
        onChoose={work?.kind === "merge" ? toggle : isEditing ? undefined : showDetails}
        onPlace={work?.kind === "edit" || work?.kind === "split" ? pins.moveActive : undefined}
      />
      {work?.kind === "edit" && (
        <DangerEditor danger={work.danger} types={types} pins={pins} onClose={close} />
      )}
      {!isEditing && (
        <Paged query={dangers}>
          {(rows) => (
            <Table
              label={write("dashboard.dangers")}
              rows={rows}
              columns={columns}
              keyOf={({ id }) => id}
              empty="dashboard.map_empty"
            />
          )}
        </Paged>
      )}
      {work?.kind === "merge" && (
        <MergePanel
          danger={work.danger}
          types={types}
          points={points.data ?? []}
          chosen={work.others}
          onToggle={toggle}
          onClose={close}
        />
      )}
      {work?.kind === "split" && <SplitPanel danger={work.danger} pins={pins} onClose={close} />}
      {work?.kind === "history" && <DangerHistory danger={work.danger} types={types} onClose={close} />}
      {work?.kind === "details" && (
        <DangerDialog id={work.id} types={types} onWork={start} onShow={showDetails} onClose={close} />
      )}
    </>
  );
}
