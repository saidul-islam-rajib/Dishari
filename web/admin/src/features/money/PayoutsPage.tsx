import { useState } from "react";
import { useTexts } from "@/shared/texts.ts";
import { Moment, Page, Table } from "@/shared/ui/basics.tsx";
import { Chooser } from "@/shared/ui/form.tsx";
import { Badge, Filters } from "@/shared/ui/layout.tsx";
import { Amount } from "@/shared/ui/Money.tsx";
import { Paged } from "@/shared/ui/paged.tsx";
import { Decide } from "./Decide.tsx";
import { type PayoutState, payoutsPath, tones, useMoneyNames, usePayouts } from "./money.ts";
import { PickedPerson } from "./PaymentsPage.tsx";
import { PersonCode } from "./parts.tsx";

const states = ["Approval", "Sending", "Sent", "Refused", "Stopped"] as const satisfies PayoutState[];

export function PayoutsPage() {
  const { write } = useTexts();
  const { nameWay } = useMoneyNames();
  const [state, setState] = useState("");
  const [accountId, setAccountId] = useState("");
  const payouts = usePayouts({ state, accountId });

  return (
    <Page title={write("dashboard.payouts")} help={write("dashboard.payouts_help")}>
      <Filters>
        <Chooser
          label={write("dashboard.money_state")}
          value={state}
          choices={[
            { value: "", label: write("dashboard.money_all") },
            ...states.map((value) => ({ value, label: write(`dashboard.payout_state.${value}`) })),
          ]}
          onChoose={setState}
        />
      </Filters>
      <PickedPerson id={accountId} onClear={() => setAccountId("")} />
      <Paged query={payouts}>
        {(rows) => (
          <Table
            label={write("dashboard.payouts")}
            rows={rows}
            keyOf={({ id }) => id}
            empty="dashboard.payouts_none"
            columns={[
              { title: "dashboard.money_when", show: ({ madeAt }) => <Moment at={madeAt} /> },
              {
                title: "dashboard.money_person",
                show: ({ accountId: person }) => <PersonCode id={person} onPick={setAccountId} />,
              },
              {
                title: "dashboard.payout_place",
                show: ({ way, lastDigits }) =>
                  way &&
                  write("dashboard.payout_place_digits", { way: nameWay(way), digits: lastDigits ?? "" }),
              },
              {
                title: "dashboard.money_amount",
                show: ({ paisa, isAsked }) => (
                  <Amount
                    paisa={paisa}
                    under={write(isAsked ? "dashboard.payout_asked" : "dashboard.payout_daily")}
                  />
                ),
              },
              {
                title: "dashboard.money_state",
                show: ({ state: shown }) => (
                  <Badge tone={tones[shown]}>{write(`dashboard.payout_state.${shown}`)}</Badge>
                ),
              },
              {
                title: "dashboard.actions",
                show: (payout) =>
                  payout.state === "Approval" && (
                    <Decide
                      id={payout.id}
                      path={payoutsPath}
                      paisa={payout.paisa}
                      isOwn={(ownId) => payout.accountId === ownId}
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
