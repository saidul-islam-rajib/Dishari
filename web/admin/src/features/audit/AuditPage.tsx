import { useId } from "react";
import { useSearchParams } from "react-router";
import { explain } from "@/shared/api.ts";
import { hasText, listTexts, useTexts } from "@/shared/texts.ts";
import { Button, type Column, Moment, Page, Table } from "@/shared/ui/basics.tsx";
import { Labelled } from "@/shared/ui/form.tsx";
import { Filters, TextButton, Toolbar, Wrong } from "@/shared/ui/layout.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";

interface AuditRecord {
  id: string;
  at: string;
  by: string;
  byName: string | null;
  action: string;
  target: string;
  targetName: string;
  reason: string | null;
  failures: string[];
}

const prefix = "audit.";
const moments = ["from", "until"] as const;
const longId = /^([0-9a-f]{8})(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/;
const shorten = (name: string) => name.replace(longId, "$1");
const chosenByRow = ["by", "target"] as const;

export function AuditPage() {
  const { write } = useTexts();
  const [address, setAddress] = useSearchParams();
  const given = Object.fromEntries(address);
  const filter = {
    ...given,
    ...Object.fromEntries(
      moments
        .filter((name) => !Number.isNaN(Date.parse(given[name] ?? "")))
        .map((name) => [name, new Date(given[name] ?? "").toISOString()]),
    ),
  };
  const records = usePaged<AuditRecord>({
    queryKey: ["audit"],
    path: "/admin/audit",
    filter,
    from: "before",
    idOf: (record) => record.id,
  });
  const nameAction = (action: string) => {
    const key = `${prefix}${action}`;
    return hasText(key) ? write(key) : action;
  };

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

  const nameChosen = {
    by: records.data?.find((record) => record.by === given.by)?.byName ?? given.by,
    target: records.data?.find((record) => record.target === given.target)?.targetName ?? given.target,
  };
  const columns: Column<AuditRecord>[] = [
    { title: "dashboard.when", show: ({ at }) => <Moment at={at} /> },
    {
      title: "dashboard.who",
      show: ({ by, byName }) => (
        <TextButton
          label={write("dashboard.only_named", { target: byName ?? by })}
          onClick={() => choose("by", by)}
        >
          {byName ?? by}
        </TextButton>
      ),
    },
    { title: "dashboard.action", show: ({ action }) => nameAction(action) },
    {
      title: "dashboard.target",
      show: ({ target, targetName }) =>
        target && (
          <TextButton
            label={write("dashboard.only_named", { target: targetName })}
            onClick={() => choose("target", target)}
          >
            {targetName && shorten(targetName)}
          </TextButton>
        ),
    },
    { title: "dashboard.reason", show: ({ reason }) => reason },
    {
      title: "dashboard.result",
      show: ({ failures }) =>
        failures.length === 0 ? (
          write("dashboard.done")
        ) : (
          <Wrong>
            {write("dashboard.stopped", {
              why: failures.map((code) => explain({ code }, write)).join(" "),
            })}
          </Wrong>
        ),
    },
  ];

  return (
    <Page title={write("dashboard.audit")} help={write("dashboard.audit_help")}>
      <Filters>
        <Filter name="action" value={given.action} onChoose={choose}>
          <option value="">{write("dashboard.every_action")}</option>
          {listTexts(prefix).map((key) => (
            <option key={key} value={key.slice(prefix.length)}>
              {write(key)}
            </option>
          ))}
        </Filter>
        {moments.map((name) => (
          <Filter key={name} name={name} value={given[name]} onChoose={choose} />
        ))}
      </Filters>
      <Toolbar>
        {chosenByRow
          .filter((name) => given[name])
          .map((name) => (
            <Button
              key={name}
              look="plain"
              aria-label={write("dashboard.stop_filter", { target: nameChosen[name] })}
              onClick={() => choose(name, "")}
            >
              {nameChosen[name]} <span aria-hidden="true">{"\u00d7"}</span>
            </Button>
          ))}
      </Toolbar>
      <Paged query={records}>
        {(rows) => (
          <Table
            label={write("dashboard.audit")}
            rows={rows}
            columns={columns}
            keyOf={(record) => record.id}
            empty="dashboard.no_records"
          />
        )}
      </Paged>
    </Page>
  );
}

const filterTitles = {
  action: "dashboard.action",
  from: "dashboard.from",
  until: "dashboard.until",
} as const;

interface FilterProps {
  name: keyof typeof filterTitles;
  value: string | undefined;
  onChoose: (name: string, value: string) => void;
  children?: React.ReactNode;
}

function Filter({ name, value = "", onChoose, children }: FilterProps) {
  const id = useId();
  const { write } = useTexts();
  const shared = {
    id,
    value,
    onChange: (event: { target: { value: string } }) => onChoose(name, event.target.value),
  };

  return (
    <Labelled id={id} label={write(filterTitles[name])}>
      {children ? <select {...shared}>{children}</select> : <input {...shared} type="datetime-local" />}
    </Labelled>
  );
}
