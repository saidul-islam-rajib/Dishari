import { useMemo, useState } from "react";
import { useSearchParams } from "react-router";
import { addValues } from "@/shared/api.ts";
import type { MapPoint } from "@/shared/map/adapter.ts";
import { MapView } from "@/shared/map/MapView.tsx";
import { useIsAllowed } from "@/shared/permissions.ts";
import { readLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, type Column, Loaded, Moment, Page, Problems, Table } from "@/shared/ui/basics.tsx";
import { Chooser } from "@/shared/ui/form.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { DangerDialog } from "./DangerDialog.tsx";
import { DangerEditor } from "./DangerEditor.tsx";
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
import { emptyPin, pinOf, showPins, usePins } from "./pins.ts";

type Work = { kind: "details"; id: string } | { kind: "edit"; danger?: Danger };

export function HoleMapPage() {
  const { write } = useTexts();
  const types = useDangerTypes();

  return (
    <Page title={write("dashboard.map")}>
      <Loaded query={types}>{(known) => <HoleMap types={known} />}</Loaded>
    </Page>
  );
}

function HoleMap({ types }: { types: DangerType[] }) {
  const { write } = useTexts();
  const { nameType, nameDanger, nameDirection } = useDangerTexts(types);
  const [address, setAddress] = useSearchParams();
  const canChange = useIsAllowed("dangers.change");
  const [work, setWork] = useState<Work>();
  const pins = usePins();
  const isEditing = work?.kind === "edit";
  const editedId = isEditing ? work.danger?.id : undefined;
  const type = address.get("type") ?? "";
  const state = states.find((name) => name === address.get("state")) ?? "Active";
  const filter: Record<string, string> = {
    ...(type && { type }),
    ...(state === "Ended" ? { ended: "true" } : { state }),
  };
  const points = useDangerPoints(addValues("", filter));
  const dangers = usePaged<Danger>({
    queryKey: [...dangersKey, "list"],
    path: dangersPath,
    filter,
    from: "after",
    idOf: ({ id }) => id,
    load: readLive,
  });
  const known = useMemo<MapPoint[]>(
    () =>
      (points.data ?? []).map((point) => ({
        id: point.id,
        latitude: point.latitude,
        longitude: point.longitude,
        title: nameDanger(point.type, point.latitude, point.longitude),
        look: point.warns ? "loud" : "quiet",
      })),
    [points.data, nameDanger],
  );

  const shown = useMemo(
    () => [
      ...known.filter(({ id }) => id !== editedId),
      ...showPins(pins.pins, write("dashboard.chosen_place")),
    ],
    [known, editedId, pins.pins, write],
  );

  function close() {
    setWork(undefined);
    pins.start([]);
  }

  function edit(danger?: Danger) {
    pins.start([danger ? pinOf(danger.details) : emptyPin]);
    setWork({ kind: "edit", ...(danger && { danger }) });
  }

  function showDetails(id: string) {
    if (!isEditing) {
      setWork({ kind: "details", id });
    }
  }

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
        <button
          type="button"
          className="link"
          aria-label={write("dashboard.details_of", {
            target: nameDanger(key, place.latitude, place.longitude),
          })}
          onClick={() => showDetails(id)}
        >
          {nameType(key)}
        </button>
      ),
    },
    {
      title: "dashboard.warning",
      show: ({ warns }) => write(warns ? "dashboard.warns" : "dashboard.warns_not"),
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
        <search className="filters">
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
        </search>
      )}
      <p role="status" className="help chosen">
        {points.data && write("dashboard.dangers_on_map", { count: points.data.length })}
      </p>
      <Problems error={points.error} />
      {canChange && !isEditing && (
        <div className="actions chosen">
          <Button onClick={() => edit()}>{write("dashboard.add_danger")}</Button>
        </div>
      )}
      <MapView points={shown} onChoose={showDetails} onPlace={isEditing ? pins.moveActive : undefined} />
      {isEditing && <DangerEditor danger={work.danger} types={types} pins={pins} onClose={close} />}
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
      {work?.kind === "details" && (
        <DangerDialog id={work.id} types={types} onChange={edit} onClose={close} />
      )}
    </>
  );
}
