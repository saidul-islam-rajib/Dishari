import { useState } from "react";
import { Link } from "react-router";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callLive, readLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, type Column, Dialog, Moment, Table } from "@/shared/ui/basics.tsx";
import { Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Actions, PlainList } from "@/shared/ui/layout.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  type Danger,
  type DangerFacts,
  type DangerType,
  dangersKey,
  dangersPath,
  useDangerTexts,
} from "./dangers.ts";
import { FactValue, useFacts } from "./facts.tsx";

interface DangerChange {
  version: number;
  kind:
    | "Added"
    | "Changed"
    | "Merged"
    | "Split"
    | "Undone"
    | "Repaired"
    | "Filled"
    | "WashedOut"
    | "Confirmed"
    | "Visited";
  facts: DangerFacts;
  changedAt: string;
  reason: string | null;
}

interface DangerHistoryProps {
  danger: Danger;
  types: DangerType[];
  onClose: () => void;
}

export function DangerHistory({ danger, types, onClose }: DangerHistoryProps) {
  const { write } = useTexts();
  const { nameDanger } = useDangerTexts(types);
  const canChange = useIsAllowed("dangers.change");
  const canSeeWho = useIsAllowed("audit.view");
  const change = useChange(dangersKey);
  const [undone, setUndone] = useState<number>();
  const { type, place } = danger.details;
  const history = usePaged<DangerChange>({
    queryKey: [...dangersKey, "history", danger.id],
    path: `${dangersPath}/${danger.id}/history`,
    from: "before",
    idOf: ({ version }) => version,
    load: readLive,
  });
  const last = history.data?.[0];
  const columns: Column<DangerChange>[] = [
    { title: "dashboard.action", show: ({ kind }) => write(`dashboard.danger_change.${kind}`) },
    {
      title: "dashboard.what_changed",
      show: ({ version, facts }) => (
        <WhatChanged
          types={types}
          facts={facts}
          before={history.data?.find((older) => older.version === version - 1)?.facts}
        />
      ),
    },
    { title: "dashboard.when", show: ({ changedAt }) => <Moment at={changedAt} /> },
    { title: "dashboard.reason", show: ({ reason }) => reason },
  ];

  async function undo({ reason }: FormValues) {
    await change(() => callLive("POST", `${dangersPath}/undo`, { id: danger.id, version: undone, reason }));
    setUndone(undefined);
  }

  return (
    <Dialog
      title={write("dashboard.history_named", { target: nameDanger(type, place.latitude, place.longitude) })}
      onClose={onClose}
      isWide
    >
      {undone !== undefined && (
        <Form action="dashboard.undo" send={undo} onCancel={() => setUndone(undefined)}>
          <p>{write("dashboard.undo_last_help")}</p>
          <ReasonField />
        </Form>
      )}
      <Paged query={history}>
        {(rows) => (
          <Table
            label={write("dashboard.history")}
            rows={rows}
            columns={columns}
            keyOf={({ version }) => String(version)}
            empty="dashboard.no_changes"
          />
        )}
      </Paged>
      <Actions>
        {canChange && undone === undefined && last && last.kind !== "Undone" && (
          <Button look="plain" onClick={() => setUndone(last.version)}>
            {write("dashboard.undo_last")}
          </Button>
        )}
        {canSeeWho && <Link to={`/audit?target=${danger.id}`}>{write("dashboard.see_who")}</Link>}
        <Button look="plain" onClick={onClose}>
          {write("dashboard.close")}
        </Button>
      </Actions>
    </Dialog>
  );
}

interface WhatChangedProps {
  types: DangerType[];
  facts: DangerFacts;
  before: DangerFacts | undefined;
}

function WhatChanged({ types, facts, before }: WhatChangedProps) {
  const { write } = useTexts();
  const describe = useFacts(types);
  const earlier = before && describe(before);
  const changed = describe(facts).filter(({ value }, index) =>
    earlier ? (value || null) !== (earlier[index]?.value || null) : false,
  );

  return (
    changed.length > 0 && (
      <PlainList>
        {changed.map((fact) => (
          <li key={fact.title}>
            <strong>{write(fact.title)}</strong> <FactValue {...fact} />
          </li>
        ))}
      </PlainList>
    )
  );
}
