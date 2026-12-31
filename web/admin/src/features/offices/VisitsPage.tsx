import { useState } from "react";
import { callSupport } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Moment, Page, Problems } from "@/shared/ui/basics.tsx";
import { Field } from "@/shared/ui/form.tsx";
import { Badge, Empty, RowCard, type Tone } from "@/shared/ui/layout.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { type OfficeVisit, useVisits, type VisitState, visitsKey, visitsPath } from "./offices.ts";

const tones: Record<VisitState, Tone> = {
  Booked: "info",
  Came: "good",
  Missed: "warn",
  Cancelled: "quiet",
  CancelledByOffice: "quiet",
};

export function VisitsPage() {
  const { write } = useTexts();
  const [day, setDay] = useState("");
  const visits = useVisits(day);

  return (
    <Page title={write("dashboard.office_visits")} help={write("dashboard.office_visits_help")}>
      <Field name="day" type="date" label={write("dashboard.visit_day")} value={day} onChange={setDay} />
      <Loaded query={visits}>
        {(list) => (
          <>
            {list.length === 0 && <Empty>{write("dashboard.no_office_visits")}</Empty>}
            {list.map((visit) => (
              <VisitCard key={visit.id} visit={visit} />
            ))}
          </>
        )}
      </Loaded>
    </Page>
  );
}

function VisitCard({ visit }: { visit: OfficeVisit }) {
  const { write } = useTexts();
  const change = useChange(visitsKey);
  const [error, setError] = useState<unknown>();
  const { id, number, office, startsAt, state, about, reason } = visit;
  const isOpen = state !== "Cancelled" && state !== "CancelledByOffice";
  const finish = (came: boolean) =>
    change(() => callSupport("POST", `${visitsPath}/finish`, { id, came })).then(
      () => setError(undefined),
      setError,
    );

  return (
    <RowCard
      title={write("dashboard.visit_named", { number })}
      about={
        <>
          <p>
            <Moment at={startsAt} />
          </p>
          <p>{office}</p>
          {about && <p>{about}</p>}
          {reason && <p>{write("dashboard.visit_reason", { reason })}</p>}
          <Problems error={error} />
        </>
      }
      state={<Badge tone={tones[state]}>{write(`dashboard.visit_state.${state}`)}</Badge>}
      actions={
        isOpen && (
          <>
            {state !== "Came" && (
              <Button onClick={() => finish(true)}>{write("dashboard.visit_came")}</Button>
            )}
            {state !== "Missed" && (
              <Button look="plain" onClick={() => finish(false)}>
                {write("dashboard.visit_missed")}
              </Button>
            )}
            {state === "Booked" && (
              <ReasonButton
                text="dashboard.visit_cancel"
                title={write("dashboard.visit_cancel_named", { number })}
                help="dashboard.visit_cancel_help"
                isDangerous
                send={(why) => change(() => callSupport("POST", `${visitsPath}/cancel`, { id, reason: why }))}
              />
            )}
          </>
        )
      }
    />
  );
}
