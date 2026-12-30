import { useMutation } from "@tanstack/react-query";
import { useLocation } from "react-router";
import { callSupport } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Notice, Page } from "@/shared/ui/basics.tsx";
import { Form } from "@/shared/ui/form.tsx";
import { Alone } from "@/shared/ui/layout.tsx";

export function StopContactPage() {
  const { write } = useTexts();
  const key = useLocation().hash.slice(1);
  const stop = useMutation({ mutationFn: () => callSupport("POST", "/contacts/stop", { key }) });

  return (
    <Alone>
      <Page title={write("dashboard.stop_contact")}>
        {stop.isSuccess ? (
          <Notice tone="good">{write("dashboard.contact_stopped")}</Notice>
        ) : (
          <Form action="dashboard.stop_contact" send={async () => void (await stop.mutateAsync())}>
            <p>{write("dashboard.stop_contact_help")}</p>
          </Form>
        )}
      </Page>
    </Alone>
  );
}
