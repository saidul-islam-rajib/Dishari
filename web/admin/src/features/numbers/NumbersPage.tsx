import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callSupport } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Moment, Notice, Page } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Icon } from "@/shared/ui/Icon.tsx";
import { officeIcon, officeKinds } from "@/shared/ui/icons.ts";
import { Badge, Empty, Fields, RowCard } from "@/shared/ui/layout.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { type EmergencyNumber, numbersKey, numbersPath, shortTime, useNumbers } from "./numbers.ts";

export function NumbersPage() {
  const { write } = useTexts();
  const numbers = useNumbers();
  const canChange = useIsAllowed("emergency_numbers.change");
  const [isNew, setIsNew] = useState(false);

  return (
    <Page
      title={write("dashboard.numbers")}
      help={write("dashboard.numbers_help")}
      actions={
        canChange && (
          <Button icon="plus" onClick={() => setIsNew(true)}>
            {write("dashboard.new_number")}
          </Button>
        )
      }
    >
      <Loaded query={numbers}>
        {(list) => {
          const waiting = list.filter((number) => number.needsCheck).length;

          return (
            <>
              {waiting > 0 && (
                <Notice tone="warn">{write("dashboard.numbers_need_check", { count: waiting })}</Notice>
              )}
              {list.length === 0 && <Empty>{write("dashboard.no_numbers")}</Empty>}
              {list.map((number) => (
                <NumberCard key={number.id} number={number} canChange={canChange} />
              ))}
            </>
          );
        }}
      </Loaded>
      {isNew && <EditNumber onDone={() => setIsNew(false)} />}
    </Page>
  );
}

function NumberCard({ number, canChange }: { number: EmergencyNumber; canChange: boolean }) {
  const { write } = useTexts();
  const change = useChange(numbersKey);
  const [isOpen, setIsOpen] = useState(false);
  const { id, version, office, hours, checkedAt } = number;
  const send = (step: string) => (reason: string) =>
    change(() => callSupport("POST", `${numbersPath}/${step}`, { id, version, reason }));

  return (
    <>
      <RowCard
        title={office}
        sign={<Icon name={officeIcon(number.kind)} />}
        about={
          <>
            <p>
              {write("dashboard.number_about", {
                kind: write(`dashboard.number_kind.${number.kind}`),
                number: number.number,
              })}
            </p>
            <p>
              {hours
                ? write("dashboard.open_from_to", { from: shortTime(hours.from), to: shortTime(hours.to) })
                : write("dashboard.always_open")}
            </p>
            <p>{write("dashboard.number_source", { source: number.source })}</p>
          </>
        }
        state={
          <>
            {checkedAt === null ? (
              <Badge tone="bad">{write("dashboard.never_checked")}</Badge>
            ) : (
              <Badge tone={number.needsCheck ? "warn" : "good"}>
                {write(number.needsCheck ? "dashboard.check_again" : "dashboard.checked")}
              </Badge>
            )}
            {checkedAt && <Moment at={checkedAt} />}
          </>
        }
        actions={
          canChange && (
            <>
              <ReasonButton
                text="dashboard.number_works"
                title={write("dashboard.number_works_named", { target: office })}
                help="dashboard.number_works_help"
                send={send("check")}
              />
              <Button
                look="plain"
                aria-label={write("dashboard.change_named", { target: office })}
                onClick={() => setIsOpen(true)}
              >
                {write("dashboard.change")}
              </Button>
              <ReasonButton
                text="dashboard.remove"
                title={write("dashboard.remove_named", { target: office })}
                send={send("remove")}
                isDangerous
              />
            </>
          )
        }
      />
      {isOpen && <EditNumber number={number} onDone={() => setIsOpen(false)} />}
    </>
  );
}

function EditNumber({ number, onDone }: { number?: EmergencyNumber; onDone: () => void }) {
  const { write } = useTexts();
  const change = useChange(numbersKey);
  const [kind, setKind] = useState<string | undefined>(number?.kind ?? officeKinds[0]);
  const [id] = useState(() => number?.id ?? crypto.randomUUID());

  async function save({ from, to, place, roads = "", ...details }: FormValues) {
    const hours = from || to ? { from: from || to, to: to || from } : null;
    await change(() =>
      callSupport("PUT", numbersPath, {
        ...details,
        id,
        hours,
        place: Number(place),
        roads: roads
          .split("\n")
          .map((road) => road.trim())
          .filter(Boolean),
        version: number?.version ?? 0,
      }),
    );
    onDone();
  }

  return (
    <Dialog
      title={
        number ? write("dashboard.change_named", { target: number.office }) : write("dashboard.new_number")
      }
      onClose={onDone}
    >
      <Form action="dashboard.save" send={save} onCancel={onDone}>
        <Field
          name="kind"
          label={write("dashboard.number_kind")}
          value={kind}
          onChange={setKind}
          choices={officeKinds.map((kind) => ({
            value: kind,
            label: write(`dashboard.number_kind.${kind}`),
          }))}
        />
        <Field name="office" label={write("dashboard.office")} value={number?.office} />
        <Field
          name="number"
          type="tel"
          label={write("dashboard.phone_number")}
          help={write("dashboard.phone_number_help")}
          value={number?.number}
        />
        <Field
          name="source"
          label={write("dashboard.source_of_number")}
          help={write("dashboard.source_of_number_help")}
          value={number?.source}
        />
        <Fields>
          <Field
            name="from"
            type="time"
            label={write("dashboard.opens_at")}
            value={number?.hours ? shortTime(number.hours.from) : undefined}
          />
          <Field
            name="to"
            type="time"
            label={write("dashboard.closes_at")}
            help={write("dashboard.office_hours_help")}
            value={number?.hours ? shortTime(number.hours.to) : undefined}
          />
        </Fields>
        {kind === "RoadOffice" && (
          <Field
            name="roads"
            label={write("dashboard.office_roads")}
            help={write("dashboard.office_roads_help")}
            value={number?.roads.join("\n")}
            isLong
          />
        )}
        <Field
          name="place"
          type="number"
          step={1}
          label={write("dashboard.place_in_list")}
          help={write("dashboard.place_in_list_help")}
          value={String(number?.place ?? 0)}
        />
        <ReasonField />
      </Form>
    </Dialog>
  );
}
