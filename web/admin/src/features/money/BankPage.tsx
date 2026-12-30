import { useState } from "react";
import { useMoney } from "@/shared/money.ts";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callPayments } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Notice, Page, showDay, Table } from "@/shared/ui/basics.tsx";
import { Chooser, Field, FilePicker, Form, type FormValues, ReasonField, Tick } from "@/shared/ui/form.tsx";
import { Badge, Card, Empty, Filters, PlainList } from "@/shared/ui/layout.tsx";
import { Amount } from "@/shared/ui/Money.tsx";
import { Paged } from "@/shared/ui/paged.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  type BankLine,
  type BankListAnswer,
  bankPath,
  type LineState,
  moneyKey,
  tones,
  useBankLines,
  useRefunds,
} from "./money.ts";
import { shorten } from "./parts.tsx";

const states = ["Open", "Used", "SetAside"] as const satisfies LineState[];

export function BankPage() {
  const { write } = useTexts();
  const mayManage = useIsAllowed("bank_list.manage");
  const [state, setState] = useState<string>("Open");
  const lines = useBankLines({ state });

  return (
    <Page title={write("dashboard.bank")} help={write("dashboard.bank_help")}>
      {mayManage && <AddList />}
      <Filters>
        <Chooser
          label={write("dashboard.money_state")}
          value={state}
          choices={[
            ...states.map((value) => ({ value, label: write(`dashboard.bank_state.${value}`) })),
            { value: "", label: write("dashboard.money_all") },
          ]}
          onChoose={setState}
        />
      </Filters>
      <Paged query={lines}>
        {(rows) => (
          <Table
            label={write("dashboard.bank")}
            rows={rows}
            keyOf={({ id }) => id}
            empty="dashboard.bank_none"
            columns={[
              { title: "dashboard.checked_day", show: ({ day }) => showDay(day, write) },
              {
                title: "dashboard.bank_text",
                show: ({ text, bankNumber }) => (
                  <>
                    {text}
                    <br />
                    <code>{bankNumber}</code>
                  </>
                ),
              },
              { title: "dashboard.money_amount", show: ({ paisa }) => <Amount paisa={paisa} /> },
              {
                title: "dashboard.money_state",
                show: ({ state: shown }) => (
                  <Badge tone={tones[shown]}>{write(`dashboard.bank_state.${shown}`)}</Badge>
                ),
              },
              {
                title: "dashboard.actions",
                show: (line) => mayManage && line.state !== "Used" && <Sort line={line} />,
              },
            ]}
          />
        )}
      </Paged>
    </Page>
  );
}

function AddList() {
  const { write } = useTexts();
  const change = useChange(moneyKey);
  const [answer, setAnswer] = useState<BankListAnswer>();

  async function add(_: FormValues, data: FormData) {
    const file = data.get("content");
    const content = file instanceof File ? await file.text() : "";
    const name = file instanceof File ? file.name : "";
    setAnswer(undefined);
    setAnswer(await change(() => callPayments<BankListAnswer>("POST", bankPath, { name, content })));
  }

  return (
    <Card title={write("dashboard.bank_add")}>
      <Form action="dashboard.bank_send" send={add}>
        <FilePicker
          name="content"
          label={write("dashboard.bank_file")}
          help={write("dashboard.bank_file_help")}
          accept={[".csv", "text/csv"]}
        />
      </Form>
      {answer && <Notice tone="good">{write("dashboard.bank_added", { ...answer })}</Notice>}
    </Card>
  );
}

type Use = "payment" | "refund" | "OwnMoney" | "BankCharge" | "aside";

const usesOf = ({ paisa, state }: BankLine): Use[] => [
  paisa > 0 ? "payment" : "refund",
  "OwnMoney",
  "BankCharge",
  ...(state === "Open" ? ["aside" as const] : []),
];

function Sort({ line }: { line: BankLine }) {
  const { write } = useTexts();
  const change = useChange(moneyKey);
  const uses = usesOf(line);
  const [isOpen, setIsOpen] = useState(false);
  const [use, setUse] = useState<Use>(uses[0] ?? "aside");
  const [refundId, setRefundId] = useState("");
  const title = write("dashboard.bank_sort_named", { target: line.bankNumber });
  const close = () => setIsOpen(false);

  const post = (path: string, body: object) =>
    change(() => callPayments("POST", `${bankPath}/${path}`, { id: line.id, ...body }));

  async function sort({ reference, reason }: FormValues) {
    const ways: Record<Use, () => Promise<unknown>> = {
      payment: () => post("match", { reference, reason }),
      refund: () => post("match-refund", { refundId }),
      OwnMoney: () => post("book", { use, reason }),
      BankCharge: () => post("book", { use, reason }),
      aside: () => post("set-aside", { reason }),
    };
    await ways[use]();
    close();
  }

  return (
    <>
      <Button look="plain" aria-label={title} onClick={() => setIsOpen(true)}>
        {write("dashboard.bank_sort")}
      </Button>
      {isOpen && (
        <Dialog title={title} onClose={close}>
          <div>
            <Amount paisa={line.paisa} under={line.text} />
          </div>
          <Chooser
            label={write("dashboard.bank_use")}
            value={use}
            choices={uses.map((value) => ({ value, label: write(`dashboard.bank_use.${value}`) }))}
            onChoose={(value) => setUse(value as Use)}
          />
          {use === "refund" ? (
            <RefundForm line={line} picked={refundId} onPick={setRefundId} send={sort} onCancel={close} />
          ) : (
            <Form action="dashboard.bank_sort" send={sort} onCancel={close}>
              <p>{write(`dashboard.bank_use_help.${use}`)}</p>
              {use === "payment" && (
                <Field
                  name="reference"
                  label={write("dashboard.bank_reference")}
                  help={write("dashboard.bank_reference_help")}
                />
              )}
              <ReasonField />
            </Form>
          )}
        </Dialog>
      )}
    </>
  );
}

interface RefundFormProps {
  line: BankLine;
  picked: string;
  onPick: (id: string) => void;
  send: (values: FormValues) => Promise<unknown>;
  onCancel: () => void;
}

function RefundForm({ line, picked, onPick, send, onCancel }: RefundFormProps) {
  const { write } = useTexts();
  const refunds = useRefunds({ state: "Sending" });
  const show = useMoney();

  return (
    <Paged query={refunds}>
      {(rows) => {
        const fitting = rows.filter(({ route, paisa }) => route === "ByHand" && paisa === -line.paisa);
        return fitting.length === 0 ? (
          <Empty>{write("dashboard.bank_no_refund")}</Empty>
        ) : (
          <Form action="dashboard.bank_sort" send={send} onCancel={onCancel}>
            <p>{write("dashboard.bank_use_help.refund")}</p>
            <PlainList>
              {fitting.map(({ id, orderId, paisa }) => (
                <li key={id}>
                  <Tick
                    isOne
                    name="refund"
                    label={write("dashboard.bank_refund", { amount: show(paisa), order: shorten(orderId) })}
                    isChecked={id === picked}
                    onChange={() => onPick(id)}
                  />
                </li>
              ))}
            </PlainList>
          </Form>
        );
      }}
    </Paged>
  );
}
