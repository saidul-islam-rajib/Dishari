import { useState } from "react";
import { toPaisa, useMoney } from "@/shared/money.ts";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callPayments } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Moment, Notice, Page, Table } from "@/shared/ui/basics.tsx";
import { Chooser, Field, Form } from "@/shared/ui/form.tsx";
import { Badge, Filters, Toolbar } from "@/shared/ui/layout.tsx";
import { Amount } from "@/shared/ui/Money.tsx";
import { Paged } from "@/shared/ui/paged.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  moneyKey,
  type Payment,
  type PaymentState,
  type Refund,
  refundsPath,
  tones,
  useMoneyNames,
  usePayments,
} from "./money.ts";
import { PersonCode, shorten } from "./parts.tsx";

const states = ["Paid", "Open", "Expired", "Withdrawn"] as const satisfies PaymentState[];

export function PaymentsPage() {
  const { write } = useTexts();
  const { nameOrder, nameWay } = useMoneyNames();
  const [state, setState] = useState("");
  const [orderId, setOrderId] = useState("");
  const [personId, setPersonId] = useState("");
  const payments = usePayments({ state, orderId, personId });

  return (
    <Page title={write("dashboard.payments")} help={write("dashboard.payments_help")}>
      <Filters>
        <Chooser
          label={write("dashboard.money_state")}
          value={state}
          choices={[
            { value: "", label: write("dashboard.money_all") },
            ...states.map((value) => ({ value, label: write(`dashboard.payment_state.${value}`) })),
          ]}
          onChoose={setState}
        />
        <Form
          action="dashboard.payments_search"
          send={async (values) => setOrderId((values.orderId ?? "").trim())}
        >
          <Field
            name="orderId"
            label={write("dashboard.order_number")}
            help={write("dashboard.order_number_help")}
          />
        </Form>
      </Filters>
      <PickedPerson id={personId} onClear={() => setPersonId("")} />
      <Paged query={payments}>
        {(rows) => (
          <Table
            label={write("dashboard.payments")}
            rows={rows}
            keyOf={({ orderId: order, personId: person }) => `${order}-${person}`}
            empty="dashboard.payments_none"
            columns={[
              { title: "dashboard.money_when", show: ({ at }) => <Moment at={at} /> },
              {
                title: "dashboard.money_order",
                show: ({ kind, orderId: order }) => (
                  <>
                    {nameOrder(kind)}
                    <br />
                    <code>{order}</code>
                  </>
                ),
              },
              {
                title: "dashboard.money_person",
                show: ({ personId: person }) => <PersonCode id={person} onPick={setPersonId} />,
              },
              {
                title: "dashboard.money_amount",
                show: (payment) => <PaidAmount payment={payment} />,
              },
              {
                title: "dashboard.money_state",
                show: ({ state: shown, isCash, way }) => (
                  <Badge tone={tones[shown]}>
                    {shown === "Paid"
                      ? write("dashboard.paid_with", {
                          way: isCash ? write("app.pay_way.cash") : nameWay(way ?? ""),
                        })
                      : write(`dashboard.payment_state.${shown}`)}
                  </Badge>
                ),
              },
              { title: "dashboard.actions", show: (payment) => <GiveBack payment={payment} /> },
            ]}
          />
        )}
      </Paged>
    </Page>
  );
}

export function PickedPerson({ id, onClear }: { id: string; onClear: () => void }) {
  const { write } = useTexts();

  return (
    id && (
      <Toolbar>
        <span>{write("dashboard.money_one_person", { code: shorten(id) })}</span>
        <Button look="plain" icon="x" onClick={onClear}>
          {write("dashboard.money_everyone")}
        </Button>
      </Toolbar>
    )
  );
}

function PaidAmount({ payment }: { payment: Payment }) {
  const { write } = useTexts();
  const show = useMoney();

  return (
    <Amount
      paisa={payment.paisa}
      under={payment.backPaisa > 0 && write("dashboard.went_back", { amount: show(payment.backPaisa) })}
    />
  );
}

function GiveBack({ payment }: { payment: Payment }) {
  const { write } = useTexts();
  const show = useMoney();
  const change = useChange(moneyKey);
  const mayGive = useIsAllowed("refunds.give");
  const [answer, setAnswer] = useState<Refund>();
  const left = payment.paisa - payment.backPaisa;

  if (answer) {
    return (
      <Notice tone="good">
        {write(answer.state === "Approval" ? "dashboard.refund_waits" : "dashboard.refund_made", {
          amount: show(answer.paisa),
        })}
      </Notice>
    );
  }

  return (
    mayGive &&
    payment.state === "Paid" &&
    left > 0 && (
      <ReasonButton
        text="dashboard.money_back"
        title={write("dashboard.money_back_named", { target: shorten(payment.orderId) })}
        help={payment.isCash ? "dashboard.money_back_cash" : "dashboard.money_back_help"}
        send={async (reason, { paisa }) =>
          setAnswer(
            await change(() =>
              callPayments<Refund>("POST", refundsPath, {
                kind: payment.kind,
                orderId: payment.orderId,
                personId: payment.personId,
                paisa: toPaisa(paisa),
                reason,
              }),
            ),
          )
        }
      >
        <Field
          name="paisa"
          type="number"
          label={write("dashboard.amount_taka")}
          help={write("dashboard.amount_left", { amount: show(left) })}
        />
      </ReasonButton>
    )
  );
}
