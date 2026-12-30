import type { QueryKey } from "@tanstack/react-query";
import { useState } from "react";
import { call } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog } from "@/shared/ui/basics.tsx";
import { Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Actions } from "@/shared/ui/layout.tsx";
import { useChange } from "@/shared/useChange.ts";

interface DecisionProps {
  path: string;
  request: Record<string, string>;
  target: string;
  changed: QueryKey;
}

export function Decision({ path, request, target, changed }: DecisionProps) {
  const { write } = useTexts();
  const change = useChange(changed);
  const [approve, setApprove] = useState<boolean>();
  const close = () => setApprove(undefined);

  async function decide({ reason }: FormValues) {
    await change(() => call("POST", path, { ...request, approve, reason }));
    close();
  }

  return (
    <Actions>
      <Button
        look="plain"
        aria-label={write("dashboard.approve_named", { target })}
        onClick={() => setApprove(true)}
      >
        {write("dashboard.approve")}
      </Button>
      <Button
        look="plain"
        aria-label={write("dashboard.refuse_named", { target })}
        onClick={() => setApprove(false)}
      >
        {write("dashboard.refuse")}
      </Button>
      {approve !== undefined && (
        <Dialog
          title={write(approve ? "dashboard.approve_named" : "dashboard.refuse_named", { target })}
          onClose={close}
        >
          <Form
            action={approve ? "dashboard.approve" : "dashboard.refuse"}
            send={decide}
            onCancel={close}
            isDangerous={!approve}
          >
            <ReasonField />
          </Form>
        </Dialog>
      )}
    </Actions>
  );
}
