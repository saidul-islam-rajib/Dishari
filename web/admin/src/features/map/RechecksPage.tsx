import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { addValues, type PageOf } from "@/shared/api.ts";
import { readLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { type Column, Moment, Page, Table } from "@/shared/ui/basics.tsx";
import { Help } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import {
  type Danger,
  type DangerType,
  dangersKey,
  dangersPath,
  refreshEvery,
  useDangerTexts,
  useDangerTypes,
} from "./dangers.ts";

const shownAtOnce = 100;

export function RechecksPage() {
  const { write } = useTexts();
  const types = useDangerTypes();

  return (
    <Page title={write("dashboard.rechecks")} help={write("dashboard.rechecks_help")}>
      <Loaded query={types}>{(known) => <Rechecks types={known} />}</Loaded>
    </Page>
  );
}

function Rechecks({ types }: { types: DangerType[] }) {
  const { write } = useTexts();
  const { nameDanger } = useDangerTexts(types);
  const rechecks = useQuery({
    queryKey: [...dangersKey, "rechecks"],
    queryFn: () => readLive<PageOf<Danger>>(addValues(`${dangersPath}/rechecks`, { size: shownAtOnce })),
    refetchInterval: refreshEvery,
  });
  const columns: Column<Danger>[] = [
    {
      title: "dashboard.danger_type",
      show: ({ id, details: { type, place } }) => (
        <Link to={addValues("/map", { danger: id })}>
          {nameDanger(type, place.latitude, place.longitude)}
        </Link>
      ),
    },
    { title: "dashboard.recheck_since", show: ({ recheckAt }) => recheckAt && <Moment at={recheckAt} /> },
    { title: "dashboard.wrong_warnings", show: ({ wrongWarnings }) => wrongWarnings },
    { title: "dashboard.last_confirmed", show: ({ confirmedAt }) => <Moment at={confirmedAt} /> },
    { title: "dashboard.filled", show: ({ filled }) => filled && write("dashboard.yes") },
  ];

  return (
    <Loaded query={rechecks}>
      {({ items, hasMore }) => (
        <>
          <Table
            label={write("dashboard.rechecks")}
            rows={items}
            columns={columns}
            keyOf={({ id }) => id}
            empty="dashboard.rechecks_none"
          />
          {hasMore && <Help>{write("dashboard.rechecks_more")}</Help>}
        </>
      )}
    </Loaded>
  );
}
