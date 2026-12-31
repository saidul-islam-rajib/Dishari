import { useIsAllowed } from "@/shared/permissions.ts";
import { callPayments } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Moment, Notice, Page, showDay, Table } from "@/shared/ui/basics.tsx";
import { Badge, Group } from "@/shared/ui/layout.tsx";
import { Amount, Sums } from "@/shared/ui/Money.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { type CheckRoom, type Difference, moneyKey, moneyPath, useMoneyRoom } from "./money.ts";

export function MoneyPage() {
  const { write } = useTexts();
  const room = useMoneyRoom();

  return (
    <Page title={write("dashboard.money")} help={write("dashboard.money_help")}>
      <Loaded query={room}>{(shown) => <Room room={shown} />}</Loaded>
    </Page>
  );
}

function Room({ room }: { room: CheckRoom }) {
  const { write } = useTexts();
  const { money, isLow, days, open } = room;

  return (
    <>
      {isLow && <Notice tone="bad">{write("dashboard.money_low")}</Notice>}
      <Sums
        sums={[
          {
            title: "dashboard.money_company",
            help: "dashboard.money_company_help",
            paisa: money.companyPaisa,
          },
          { title: "dashboard.money_way", help: "dashboard.money_way_help", paisa: money.onTheWayPaisa },
          {
            title: "dashboard.money_owed",
            help: "dashboard.money_owed_help",
            paisa: money.owedPaisa + money.promisedPaisa,
          },
          { title: "dashboard.money_fees", help: "dashboard.money_fees_help", paisa: money.feesPaisa },
        ]}
      />
      <Group title={write("dashboard.differences")} help={write("dashboard.differences_help")}>
        {open.length === 0 ? (
          <Notice tone="good">{write("dashboard.differences_none")}</Notice>
        ) : (
          <Differences open={open} />
        )}
      </Group>
      <Group title={write("dashboard.checked_days")}>
        <Table
          label={write("dashboard.checked_days")}
          rows={days}
          keyOf={({ day }) => day}
          empty="dashboard.checked_days_none"
          columns={[
            { title: "dashboard.checked_day", show: ({ day }) => showDay(day, write) },
            { title: "dashboard.checked_payments", show: ({ payments }) => payments },
            {
              title: "dashboard.checked_result",
              show: ({ differences }) =>
                differences === 0 ? (
                  <Badge tone="good" icon="check">
                    {write("dashboard.checked_right")}
                  </Badge>
                ) : (
                  <Badge tone="bad">{write("dashboard.checked_wrong", { count: differences })}</Badge>
                ),
            },
            { title: "dashboard.checked_at", show: ({ checkedAt }) => <Moment at={checkedAt} /> },
          ]}
        />
      </Group>
    </>
  );
}

function Differences({ open }: { open: Difference[] }) {
  const { write } = useTexts();
  const change = useChange(moneyKey);
  const mayClose = useIsAllowed("daily_check.close");

  return (
    <Table
      label={write("dashboard.differences")}
      rows={open}
      keyOf={({ id }) => id}
      empty="dashboard.differences_none"
      columns={[
        { title: "dashboard.checked_day", show: ({ day }) => showDay(day, write) },
        {
          title: "dashboard.difference",
          show: ({ kind, reference }) => (
            <>
              {write(`dashboard.difference.${kind}`)}
              <br />
              <code>{reference}</code>
            </>
          ),
        },
        { title: "dashboard.difference_book", show: ({ bookPaisa }) => <Amount paisa={bookPaisa} /> },
        { title: "dashboard.difference_other", show: ({ otherPaisa }) => <Amount paisa={otherPaisa} /> },
        {
          title: "dashboard.actions",
          show: ({ id, reference }) =>
            mayClose && (
              <ReasonButton
                text="dashboard.difference_close"
                title={write("dashboard.difference_close_named", { target: reference })}
                help="dashboard.difference_close_help"
                send={(reason) => change(() => callPayments("POST", `${moneyPath}/close`, { id, reason }))}
              />
            ),
        },
      ]}
    />
  );
}
