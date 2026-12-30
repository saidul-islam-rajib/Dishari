import { useState } from "react";
import { shortTime } from "@/features/numbers/numbers.ts";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callSupport } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Page, showDay } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Icon } from "@/shared/ui/Icon.tsx";
import { Badge, Empty, Fields, Group, RowCard } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { type Office, type OfficeHours, officesKey, officesPath, useOffices, weekDays } from "./offices.ts";

export function OfficesPage() {
  const { write } = useTexts();
  const offices = useOffices();
  const canChange = useIsAllowed("support_offices.change");
  const [edited, setEdited] = useState<Office | "new">();

  return (
    <Page
      title={write("dashboard.offices")}
      help={write("dashboard.offices_help")}
      actions={
        canChange && (
          <Button icon="plus" onClick={() => setEdited("new")}>
            {write("dashboard.new_office")}
          </Button>
        )
      }
    >
      <Loaded query={offices}>
        {(list) => (
          <>
            {list.length === 0 && <Empty>{write("dashboard.no_offices")}</Empty>}
            {list.map((office) => (
              <OfficeCard
                key={office.id}
                office={office}
                onChange={canChange ? () => setEdited(office) : undefined}
              />
            ))}
          </>
        )}
      </Loaded>
      {edited && (
        <EditOffice office={edited === "new" ? undefined : edited} onDone={() => setEdited(undefined)} />
      )}
    </Page>
  );
}

function OfficeCard({ office, onChange }: { office: Office; onChange: (() => void) | undefined }) {
  const { write } = useTexts();
  const { name, address, hours, closedOn } = office;

  return (
    <RowCard
      title={name}
      sign={<Icon name="map-pin" />}
      about={
        <>
          <p>{address}</p>
          {hours.map(({ day, from, to }) => (
            <p key={`${day}-${from}`}>
              {write("dashboard.hours_line", {
                day: write(`weekday.${day}`),
                from: shortTime(from),
                to: shortTime(to),
              })}
            </p>
          ))}
          {closedOn.length > 0 && (
            <p>
              {write("dashboard.closed_on", { days: closedOn.map((day) => showDay(day, write)).join(", ") })}
            </p>
          )}
        </>
      }
      state={hours.length === 0 && <Badge tone="warn">{write("dashboard.cannot_be_booked")}</Badge>}
      actions={
        onChange && (
          <Button
            look="plain"
            aria-label={write("dashboard.change_named", { target: name })}
            onClick={onChange}
          >
            {write("dashboard.change")}
          </Button>
        )
      }
    />
  );
}

interface Row<T> {
  key: number;
  value: T;
}

function useRows<T>(start: T[]) {
  const [rows, setRows] = useState<Row<T>[]>(() => start.map((value, key) => ({ key, value })));

  return {
    rows,
    add: (value: T) => setRows([...rows, { key: Math.max(0, ...rows.map(({ key }) => key + 1)), value }]),
    remove: (gone: number) => setRows(rows.filter(({ key }) => key !== gone)),
  };
}

const newHours: OfficeHours = { day: "Sunday", from: "09:00", to: "17:00" };

function EditOffice({ office, onDone }: { office: Office | undefined; onDone: () => void }) {
  const { write } = useTexts();
  const change = useChange(officesKey);
  const [id] = useState(() => office?.id ?? crypto.randomUUID());
  const hours = useRows(office?.hours ?? []);
  const closed = useRows(office?.closedOn ?? []);

  async function save(values: FormValues) {
    await change(() =>
      callSupport("PUT", officesPath, {
        id,
        name: values.name,
        address: values.address,
        visitsAtOnce: Number(values.visitsAtOnce),
        hours: hours.rows.map(({ key }) => ({
          day: values[`day-${key}`],
          from: values[`from-${key}`],
          to: values[`to-${key}`],
        })),
        closedOn: closed.rows.map(({ key }) => values[`closed-${key}`]).filter(Boolean),
        version: office?.version ?? 0,
        reason: values.reason,
      }),
    );
    onDone();
  }

  return (
    <Dialog
      title={
        office ? write("dashboard.change_named", { target: office.name }) : write("dashboard.new_office")
      }
      onClose={onDone}
    >
      <Form action="dashboard.save" send={save} onCancel={onDone}>
        <Field name="name" label={write("dashboard.office_name")} value={office?.name} />
        <Field name="address" label={write("dashboard.office_address")} value={office?.address} />
        <Field
          name="visitsAtOnce"
          type="number"
          step={1}
          label={write("dashboard.visits_at_once")}
          value={String(office?.visitsAtOnce ?? 1)}
        />
        <Group title={write("dashboard.office_hours")}>
          {hours.rows.map(({ key, value }) => (
            <Fields key={key}>
              <Field
                name={`day-${key}`}
                label={write("dashboard.week_day")}
                value={value.day}
                choices={weekDays.map((day) => ({ value: day, label: write(`weekday.${day}`) }))}
              />
              <Field
                name={`from-${key}`}
                type="time"
                label={write("dashboard.opens_at")}
                value={shortTime(value.from)}
              />
              <Field
                name={`to-${key}`}
                type="time"
                label={write("dashboard.closes_at")}
                value={shortTime(value.to)}
              />
              <Button look="plain" onClick={() => hours.remove(key)}>
                {write("dashboard.remove_hours")}
              </Button>
            </Fields>
          ))}
          <Button look="plain" icon="plus" onClick={() => hours.add(newHours)}>
            {write("dashboard.add_hours")}
          </Button>
        </Group>
        <Group title={write("dashboard.closed_days")}>
          {closed.rows.map(({ key, value }) => (
            <Fields key={key}>
              <Field name={`closed-${key}`} type="date" label={write("dashboard.closed_day")} value={value} />
              <Button look="plain" onClick={() => closed.remove(key)}>
                {write("dashboard.remove_closed_day")}
              </Button>
            </Fields>
          ))}
          <Button look="plain" icon="plus" onClick={() => closed.add("")}>
            {write("dashboard.add_closed_day")}
          </Button>
        </Group>
        <ReasonField />
      </Form>
    </Dialog>
  );
}
