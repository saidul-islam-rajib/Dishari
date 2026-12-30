import { useState } from "react";
import { useMoney } from "@/shared/money.ts";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callPayments } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog } from "@/shared/ui/basics.tsx";
import { Form } from "@/shared/ui/form.tsx";
import { Actions, Aside } from "@/shared/ui/layout.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { useChange } from "@/shared/useChange.ts";
import { useOwnId } from "@/shared/useWatched.ts";
import { moneyKey } from "./money.ts";

interface DecideProps {
  id: string;
  path: string;
  paisa: number;
  isOwn: (ownId: string | undefined) => boolean;
}

export function Decide({ id, path, paisa, isOwn }: DecideProps) {
  const { write } = useTexts();
  const show = useMoney();
  const change = useChange(moneyKey);
  const mayApprove = useIsAllowed("money.approve");
  const ownId = useOwnId();
  const [isOpen, setIsOpen] = useState(false);
  const amount = show(paisa);
  const title = write("dashboard.approve_named", { target: amount });
  const close = () => setIsOpen(false);

  if (!mayApprove) {
    return null;
  }

  async function approve() {
    await change(() => callPayments("POST", `${path}/approve`, { id }));
    close();
  }

  return (
    <Actions>
      {isOwn(ownId) ? (
        <Aside>{write("dashboard.not_your_own")}</Aside>
      ) : (
        <Button aria-label={title} onClick={() => setIsOpen(true)}>
          {write("dashboard.approve")}
        </Button>
      )}
      <ReasonButton
        text="dashboard.money_stop"
        title={write("dashboard.money_stop_named", { amount })}
        isDangerous
        send={(reason) => change(() => callPayments("POST", `${path}/stop`, { id, reason }))}
      />
      {isOpen && (
        <Dialog title={title} onClose={close}>
          <Form action="dashboard.approve" send={approve} onCancel={close}>
            <p>{write("dashboard.approve_money_help")}</p>
          </Form>
        </Dialog>
      )}
    </Actions>
  );
}
