import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { useParams } from "react-router";
import { useMoney } from "@/shared/money.ts";
import { callPayments, readPayments } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Notice, Page, Problems } from "@/shared/ui/basics.tsx";
import { Actions, Alone } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useMoneyNames } from "./money.ts";

interface PretendPayment {
  paisa: number;
  way: string;
  isOpen: boolean;
}

const deeds = ["Pay", "PayLess", "Wait", "Refuse"] as const;

export function PretendPaymentPage() {
  const { write } = useTexts();
  const { nameWay } = useMoneyNames();
  const show = useMoney();
  const path = `/pretend/${useParams().number}`;
  const payment = useQuery({
    queryKey: [path],
    queryFn: () => readPayments<PretendPayment>(path),
    retry: false,
  });
  const [done, setDone] = useState<(typeof deeds)[number]>();
  const [error, setError] = useState<unknown>();

  async function play(deed: (typeof deeds)[number]) {
    setError(undefined);

    try {
      await callPayments("POST", path, { deed });
      setDone(deed);
    } catch (problem) {
      setError(problem);
    }
  }

  return (
    <Alone>
      <Page title={write("dashboard.pretend")} help={write("dashboard.pretend_help")}>
        <Loaded query={payment}>
          {({ paisa, way, isOpen }) => (
            <>
              <h2>{write("dashboard.pretend_pay", { amount: show(paisa), way: nameWay(way) })}</h2>
              {done || !isOpen ? (
                <Notice tone="good">
                  {write(done ? `dashboard.pretend_done.${done}` : "dashboard.pretend_over")}
                </Notice>
              ) : (
                <Actions>
                  {deeds.map((deed) => (
                    <Button key={deed} look={deed === "Pay" ? "main" : "plain"} onClick={() => play(deed)}>
                      {write(`dashboard.pretend_deed.${deed}`)}
                    </Button>
                  ))}
                </Actions>
              )}
              <Problems error={error} />
            </>
          )}
        </Loaded>
      </Page>
    </Alone>
  );
}
