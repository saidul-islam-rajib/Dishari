import { useState } from "react";
import { callSupport } from "@/shared/session.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Moment, Notice, Page, Problems } from "@/shared/ui/basics.tsx";
import { bell } from "@/shared/ui/bell.ts";
import { Icon } from "@/shared/ui/Icon.tsx";
import { Badge, Empty, Group, RowCard } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { useOwnId } from "@/shared/useWatched.ts";
import { AlertDetails } from "./AlertDetails.tsx";
import {
  type AlertRow,
  alertsKey,
  alertsPath,
  type Duty,
  dutyKey,
  dutyPath,
  isWaiting,
  useAlerts,
  useDuty,
} from "./alerts.ts";

export function AlertsPage() {
  const { write, language } = useTexts();
  const alerts = useAlerts();
  const duty = useDuty();
  const change = useChange(dutyKey, alertsKey);
  const [error, setError] = useState<unknown>();
  const [openId, setOpenId] = useState<string>();
  const opened = alerts.data?.find(({ id }) => id === openId);

  const send = (path: string, body: object) =>
    change(() => callSupport("POST", path, body)).then(() => setError(undefined), setError);

  return (
    <Page
      title={write("dashboard.alerts")}
      help={write("dashboard.alerts_help")}
      actions={
        <>
          <Button
            look="plain"
            onClick={() => send(`${alertsPath}/practice`, { id: crypto.randomUUID(), language })}
          >
            {write("dashboard.start_practice")}
          </Button>
          {duty.data &&
            (duty.data.until ? (
              <Button look="plain" icon="bell-off" onClick={() => send(`${dutyPath}/end`, {})}>
                {write("dashboard.end_duty")}
              </Button>
            ) : (
              <Button
                icon="bell"
                onClick={async () => {
                  await bell.prepare().catch(() => false);
                  await send(`${dutyPath}/begin`, { language });
                }}
              >
                {write("dashboard.begin_duty")}
              </Button>
            ))}
        </>
      }
    >
      <Problems error={error} />
      {duty.data && <OnDuty duty={duty.data} />}
      <Loaded query={alerts}>
        {(list) => (
          <>
            <AlertGroup
              title="dashboard.open_alerts_title"
              empty="dashboard.no_open_alerts"
              alerts={list.filter(({ state }) => state === "Open")}
              onOpen={setOpenId}
            />
            <AlertGroup
              title="dashboard.closed_alerts"
              empty="dashboard.no_closed_alerts"
              alerts={list.filter(({ state }) => state === "Closed")}
              onOpen={setOpenId}
            />
          </>
        )}
      </Loaded>
      {opened && (
        <Dialog
          title={write(`dashboard.alert_source.${opened.source}`)}
          isWide
          onClose={() => setOpenId(undefined)}
        >
          <AlertDetails id={opened.id} />
        </Dialog>
      )}
    </Page>
  );
}

function OnDuty({ duty }: { duty: Duty }) {
  const { write } = useTexts();

  if (duty.onDuty.length === 0) {
    return <Notice tone="warn">{write("dashboard.nobody_on_duty")}</Notice>;
  }

  return (
    <Notice tone="good">
      {write("dashboard.on_duty", { count: duty.onDuty.length })}{" "}
      {duty.until && (
        <>
          {write("dashboard.you_are_on_duty")} <Moment at={duty.until} />
        </>
      )}
    </Notice>
  );
}

interface AlertGroupProps {
  title: TextKey;
  empty: TextKey;
  alerts: AlertRow[];
  onOpen: (id: string) => void;
}

function AlertGroup({ title, empty, alerts, onOpen }: AlertGroupProps) {
  const { write } = useTexts();

  return (
    <Group title={write(title)}>
      {alerts.length === 0 && <Empty>{write(empty)}</Empty>}
      {alerts.map((alert) => (
        <AlertCard key={alert.id} alert={alert} onOpen={() => onOpen(alert.id)} />
      ))}
    </Group>
  );
}

function AlertCard({ alert, onOpen }: { alert: AlertRow; onOpen: () => void }) {
  const { write } = useTexts();
  const title = write(`dashboard.alert_source.${alert.source}`);

  return (
    <RowCard
      title={title}
      sign={<Icon name={alert.source === "Crash" ? "triangle-alert" : "siren"} />}
      about={
        <>
          <p>{alert.place ?? write("dashboard.no_place_known")}</p>
          <Moment at={alert.raisedAt} isExact />
        </>
      }
      state={
        <>
          {alert.source === "Secret" && (
            <Badge tone="bad" icon="bell-off">
              {write("dashboard.do_not_ring")}
            </Badge>
          )}
          {alert.isPractice && <Badge tone="info">{write("dashboard.practice")}</Badge>}
          <AlertState alert={alert} />
        </>
      }
      actions={
        <Button look={isWaiting(alert) ? "main" : "plain"} onClick={onOpen}>
          {write("dashboard.open")}
        </Button>
      }
    />
  );
}

export function AlertState({ alert }: { alert: AlertRow }) {
  const { write } = useTexts();
  const ownId = useOwnId();

  if (alert.result) {
    return <Badge>{write(`dashboard.alert_result.${alert.result}`)}</Badge>;
  }

  if (alert.takenBy === null) {
    return <Badge tone="bad">{write("dashboard.nobody_took_it")}</Badge>;
  }

  return (
    <Badge tone="good">
      {write(alert.takenBy === ownId ? "dashboard.taken_by_you" : "dashboard.taken_by_another")}
    </Badge>
  );
}
