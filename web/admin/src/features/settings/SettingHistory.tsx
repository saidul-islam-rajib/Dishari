import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { call } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, type Column, Dialog, Moment, Table } from "@/shared/ui/basics.tsx";
import { Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Actions, Aside } from "@/shared/ui/layout.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { useChange } from "@/shared/useChange.ts";
import { historyKey, type Setting, settingsKey, useSettingTexts } from "./settings.ts";

interface SettingChange {
  version: number;
  value: string;
  changedAt: string;
  changedBy: string | null;
  changedByName: string | null;
  reason: string | null;
  undoes: number | null;
}

const firstVersion = 1;

export function SettingHistory({ setting, onClose }: { setting: Setting; onClose: () => void }) {
  const { write } = useTexts();
  const { describeSetting, showValue } = useSettingTexts();
  const canChange = useIsAllowed("settings.change");
  const change = useChange(settingsKey);
  const [undone, setUndone] = useState<number>();
  const { name } = describeSetting(setting);
  const history = usePaged<SettingChange>({
    queryKey: historyKey(setting.key),
    path: `/admin/settings/${setting.key}/history`,
    from: "before",
    idOf: ({ version }) => version,
  });
  const columns: Column<SettingChange>[] = [
    { title: "dashboard.value", show: ({ value }) => showValue(setting.rules, value) },
    { title: "dashboard.when", show: ({ changedAt }) => <Moment at={changedAt} /> },
    {
      title: "dashboard.who",
      show: ({ changedBy, changedByName }) => changedByName ?? changedBy ?? write("dashboard.the_system"),
    },
    {
      title: "dashboard.reason",
      show: ({ reason, undoes }) => (
        <>
          {reason}
          {undoes !== null && <Aside> {write("dashboard.undid", { change: undoes })}</Aside>}
        </>
      ),
    },
  ];

  if (canChange) {
    columns.push({
      title: "dashboard.actions",
      show: ({ version }) =>
        version > firstVersion && (
          <Button
            look="plain"
            aria-label={write("dashboard.undo_named", { change: version })}
            onClick={() => setUndone(version)}
          >
            {write("dashboard.undo")}
          </Button>
        ),
    });
  }

  async function undo({ reason }: FormValues) {
    await change(() =>
      call("POST", "/admin/settings/undo", {
        key: setting.key,
        change: undone,
        version: setting.version,
        reason,
      }),
    );
    setUndone(undefined);
  }

  return (
    <Dialog title={write("dashboard.history_named", { target: name })} onClose={onClose} isWide>
      {undone !== undefined && (
        <Form action="dashboard.undo" send={undo} onCancel={() => setUndone(undefined)}>
          <p>{write("dashboard.undo_help", { change: undone })}</p>
          <ReasonField />
        </Form>
      )}
      <Paged query={history}>
        {(rows) => (
          <Table
            label={write("dashboard.history")}
            rows={rows}
            columns={[{ title: "dashboard.number_of_change", show: ({ version }) => version }, ...columns]}
            keyOf={({ version }) => String(version)}
            empty="dashboard.no_changes"
          />
        )}
      </Paged>
      <Actions>
        <Button look="plain" onClick={onClose}>
          {write("dashboard.close")}
        </Button>
      </Actions>
    </Dialog>
  );
}
