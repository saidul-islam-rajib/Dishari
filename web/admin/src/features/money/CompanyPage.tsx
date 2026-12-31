import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callPayments } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Moment, Notice, Page } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Actions, Aside, Badge, Card, Cards, Empty, Facts } from "@/shared/ui/layout.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { useOwnId } from "@/shared/useWatched.ts";
import { type CompanyAccount, companyPath, moneyKey, tones, useCompany } from "./money.ts";

export function CompanyPage() {
  const { write } = useTexts();
  const company = useCompany();
  const mayChange = useIsAllowed("company_account.change");
  const [isAdding, setIsAdding] = useState(false);
  const change = useChange(moneyKey);
  const close = () => setIsAdding(false);

  async function add({ holder, bank, branch, number, reason }: FormValues) {
    await change(() => callPayments("POST", companyPath, { holder, bank, branch, number, reason }));
    close();
  }

  return (
    <Page
      title={write("dashboard.company")}
      help={write("dashboard.company_help")}
      actions={
        mayChange && (
          <Button icon="plus" onClick={() => setIsAdding(true)}>
            {write("dashboard.company_add")}
          </Button>
        )
      }
    >
      <Loaded query={company}>
        {({ isReady, hasPaymentCompany, accounts }) => (
          <>
            <Notice tone={isReady ? "good" : "warn"}>
              {write(
                isReady
                  ? "dashboard.company_ready"
                  : hasPaymentCompany
                    ? "dashboard.company_missing"
                    : "dashboard.company_no_partner",
              )}
            </Notice>
            {accounts.length === 0 ? (
              <Empty>{write("dashboard.company_none")}</Empty>
            ) : (
              <Cards>
                {accounts.map((account) => (
                  <AccountCard key={account.id} account={account} mayChange={mayChange} />
                ))}
              </Cards>
            )}
          </>
        )}
      </Loaded>
      {isAdding && (
        <Dialog title={write("dashboard.company_add")} onClose={close}>
          <Form action="dashboard.company_send" send={add} onCancel={close}>
            <p>{write("dashboard.company_add_help")}</p>
            <Field name="holder" label={write("dashboard.company_holder")} />
            <Field name="bank" label={write("dashboard.company_bank")} />
            <Field name="branch" label={write("dashboard.company_branch")} />
            <Field name="number" label={write("dashboard.company_number")} />
            <ReasonField />
          </Form>
        </Dialog>
      )}
    </Page>
  );
}

function AccountCard({ account, mayChange }: { account: CompanyAccount; mayChange: boolean }) {
  const { write } = useTexts();
  const change = useChange(moneyKey);
  const ownId = useOwnId();
  const name = write("dashboard.company_named", { bank: account.bank, digits: account.lastDigits });
  const [isOpen, setIsOpen] = useState(false);
  const close = () => setIsOpen(false);

  async function approve() {
    await change(() => callPayments("POST", `${companyPath}/approve`, { id: account.id }));
    close();
  }

  return (
    <Card title={name}>
      <Badge tone={tones[account.state]}>{write(`dashboard.company_state.${account.state}`)}</Badge>
      <Facts
        facts={[
          { title: "dashboard.company_holder", value: account.holder },
          { title: "dashboard.company_branch", value: account.branch },
          { title: "dashboard.company_asked", value: <Moment at={account.askedAt} /> },
        ]}
      />
      {mayChange && account.state === "Asked" && (
        <Actions>
          {account.askedBy === ownId ? (
            <Aside>{write("dashboard.not_your_own")}</Aside>
          ) : (
            <Button
              aria-label={write("dashboard.approve_named", { target: name })}
              onClick={() => setIsOpen(true)}
            >
              {write("dashboard.approve")}
            </Button>
          )}
          <ReasonButton
            text="dashboard.refuse"
            title={write("dashboard.company_refuse_named", { target: name })}
            isDangerous
            send={(reason) =>
              change(() => callPayments("POST", `${companyPath}/refuse`, { id: account.id, reason }))
            }
          />
        </Actions>
      )}
      {isOpen && (
        <Dialog title={write("dashboard.approve_named", { target: name })} onClose={close}>
          <Form action="dashboard.approve" send={approve} onCancel={close}>
            <p>{write("dashboard.company_approve_help")}</p>
          </Form>
        </Dialog>
      )}
    </Card>
  );
}
