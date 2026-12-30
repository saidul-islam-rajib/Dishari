import { useState } from "react";
import { useTexts } from "@/shared/texts.ts";
import { Moment, Page, Table } from "@/shared/ui/basics.tsx";
import { Chooser } from "@/shared/ui/form.tsx";
import { Badge, Filters } from "@/shared/ui/layout.tsx";
import { Amount } from "@/shared/ui/Money.tsx";
import { Paged } from "@/shared/ui/paged.tsx";
import { Decide } from "./Decide.tsx";
import { type RefundState, refundsPath, tones, useMoneyNames, useRefunds } from "./money.ts";
import { PickedPerson } from "./PaymentsPage.tsx";
import { PersonCode } from "./parts.tsx";

const states = ["Approval", "Sending", "Sent", "Moved", "Stopped"] as const satisfies RefundState[];

export function RefundsPage() {
  const { write } = useTexts();
  const { nameOrder } = useMoneyNames();
  const [state, setState] = useState("");
  const [personId, setPersonId] = useState("");
  const refunds = useRefunds({ state, personId });

  return (
    <Page title={write("dashboard.refunds")} help={write("dashboard.refunds_help")}>
      <Filters>
        <Chooser
          label={write("dashboard.money_state")}
          value={state}
          choices={[
            { value: "", label: write("dashboard.money_all") },
            ...states.map((value) => ({ value, label: write(`dashboard.refund_state.${value}`) })),
          ]}
          onChoose={setState}
        />
      </Filters>
      <PickedPerson id={personId} onClear={() => setPersonId("")} />
      <Paged query={refunds}>
        {(rows) => (
          <Table
            label={write("dashboard.refunds")}
            rows={rows}
            keyOf={({ id }) => id}
            empty="dashboard.refunds_none"
            columns={[
              { title: "dashboard.money_when", show: ({ madeAt }) => <Moment at={madeAt} /> },
              {
                title: "dashboard.money_order",
                show: ({ kind, orderId }) => (
                  <>
                    {nameOrder(kind)}
                    <br />
                    <code>{orderId}</code>
                  </>
                ),
              },
              {
                title: "dashboard.money_person",
                show: ({ personId: person }) => <PersonCode id={person} onPick={setPersonId} />,
              },
              {
                title: "dashboard.reason",
                show: ({ cause, reason }) => reason ?? write(`dashboard.refund_cause.${cause}`),
              },
              {
                title: "dashboard.money_amount",
                show: ({ paisa, route }) => (
                  <Amount paisa={paisa} under={write(`dashboard.refund_route.${route}`)} />
                ),
              },
              {
                title: "dashboard.money_state",
                show: ({ state: shown }) => (
                  <Badge tone={tones[shown]}>{write(`dashboard.refund_state.${shown}`)}</Badge>
                ),
              },
              {
                title: "dashboard.actions",
                show: (refund) =>
                  refund.state === "Approval" && (
                    <Decide
                      id={refund.id}
                      path={refundsPath}
                      paisa={refund.paisa}
                      isOwn={(ownId) => refund.askedBy === ownId || refund.personId === ownId}
                    />
                  ),
              },
            ]}
          />
        )}
      </Paged>
    </Page>
  );
}
