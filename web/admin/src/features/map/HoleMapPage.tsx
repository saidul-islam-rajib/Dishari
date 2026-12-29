import { useMemo, useState } from "react";
import { useSearchParams } from "react-router";
import { addValues } from "@/shared/api.ts";
import type { MapPoint } from "@/shared/map/adapter.ts";
import { MapView } from "@/shared/map/MapView.tsx";
import { readLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { type Column, Loaded, Moment, Page, Problems, Table } from "@/shared/ui/basics.tsx";
import { Chooser } from "@/shared/ui/form.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { DangerDialog } from "./DangerDialog.tsx";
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
  const [chosen, setChosen] = useState<string>();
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
  const shown = useMemo<MapPoint[]>(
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
          onClick={() => setChosen(id)}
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
      <p role="status" className="help chosen">
        {points.data && write("dashboard.dangers_on_map", { count: points.data.length })}
      </p>
      <Problems error={points.error} />
      <MapView points={shown} onChoose={setChosen} />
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
      {chosen && <DangerDialog key={chosen} id={chosen} types={types} onClose={() => setChosen(undefined)} />}
    </>
  );
}
