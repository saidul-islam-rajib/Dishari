import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Loaded } from "@/shared/ui/basics.tsx";
import { Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { useChange } from "@/shared/useChange.ts";
import { DangerVisits } from "./DangerVisits.tsx";
import {
  type Danger,
  type DangerType,
  dangersKey,
  dangersPath,
  useDanger,
  useDangerTexts,
} from "./dangers.ts";
import { type Fact, FactValue, useFacts } from "./facts.tsx";

export type DangerWork = "edit" | "merge" | "split" | "history";
type Step = "repair" | "confirm" | "fill" | "washed_out";

const steps = {
  confirm: { path: "confirm", title: "dashboard.confirm_danger", help: "dashboard.confirm_danger_help" },
  fill: { path: "fill", title: "dashboard.fill", help: "dashboard.fill_help" },
  washed_out: { path: "fill", title: "dashboard.washed_out", help: "dashboard.washed_out_help" },
  repair: { path: "repair", title: "dashboard.repair", help: "dashboard.repair_help" },
} as const;

interface DangerDialogProps {
  id: string;
  types: DangerType[];
  onWork: (kind: DangerWork, danger: Danger) => void;
  onShow: (id: string) => void;
  onClose: () => void;
}

export function DangerDialog({ id, types, onWork, onShow, onClose }: DangerDialogProps) {
  const { write } = useTexts();
  const danger = useDanger(id);
  const { nameDanger } = useDangerTexts(types);
  const details = danger.data?.details;
  const title = details
    ? nameDanger(details.type, details.place.latitude, details.place.longitude)
    : write("dashboard.loading");

  return (
    <Dialog title={title} onClose={onClose} isWide>
      <Loaded query={danger}>
        {(found) => (
          <>
            <Facts danger={found} types={types} />
            <DangerVisits id={found.id} />
            <Steps danger={found} types={types} onWork={onWork} />
            {found.mergedInto && (
              <div className="actions">
                <Button look="plain" onClick={() => found.mergedInto && onShow(found.mergedInto)}>
                  {write("dashboard.merged_into")}
                </Button>
              </div>
            )}
          </>
        )}
      </Loaded>
      <div className="actions">
        {danger.data && (
          <Button look="plain" onClick={() => danger.data && onWork("history", danger.data)}>
            {write("dashboard.history")}
          </Button>
        )}
        <Button look="plain" onClick={onClose}>
          {write("dashboard.close")}
        </Button>
      </div>
    </Dialog>
  );
}

interface StepsProps {
  danger: Danger;
  types: DangerType[];
  onWork: DangerDialogProps["onWork"];
}

function Steps({ danger, types, onWork }: StepsProps) {
  const { write } = useTexts();
  const canChange = useIsAllowed("dangers.change");
  const change = useChange(dangersKey);
  const [chosen, setChosen] = useState<{ step: Step; version: number }>();
  const isSized = types.some(({ type }) => type.key === danger.details.type && type.sized);
  const filling: Step[] = isSized ? [danger.filled ? "washed_out" : "fill"] : [];
  const possible: Step[] = ["confirm", ...filling, "repair"];

  if (!canChange || danger.state !== "Active") {
    return null;
  }

  async function take({ reason }: FormValues) {
    if (chosen) {
      const { step, version } = chosen;
      await change(() =>
        callLive("POST", `${dangersPath}/${steps[step].path}`, {
          id: danger.id,
          version,
          reason,
          ...(steps[step].path === "fill" && { filled: step === "fill" }),
        }),
      );
      setChosen(undefined);
    }
  }

  return chosen ? (
    <Form action={steps[chosen.step].title} send={take} onCancel={() => setChosen(undefined)}>
      <p>{write(steps[chosen.step].help)}</p>
      <ReasonField />
    </Form>
  ) : (
    <div className="actions">
      <Button onClick={() => onWork("edit", danger)}>{write("dashboard.change")}</Button>
      <Button look="plain" onClick={() => onWork("merge", danger)}>
        {write("dashboard.merge")}
      </Button>
      <Button look="plain" onClick={() => onWork("split", danger)}>
        {write("dashboard.split")}
      </Button>
      {possible.map((step) => (
        <Button key={step} look="plain" onClick={() => setChosen({ step, version: danger.version })}>
          {write(steps[step].title)}
        </Button>
      ))}
    </div>
  );
}

function Facts({ danger, types }: { danger: Danger; types: DangerType[] }) {
  const { write } = useTexts();
  const describe = useFacts(types);
  const facts: Fact[] = [
    { title: "dashboard.warning", value: write(danger.warns ? "dashboard.warns" : "dashboard.warns_not") },
    ...describe(danger),
    { title: "dashboard.recheck_at", value: danger.recheckAt, isMoment: true },
    { title: "dashboard.wrong_warnings", value: danger.wrongWarnings || null },
  ];

  return (
    <dl className="facts">
      {facts
        .filter(({ value }) => value)
        .map((fact) => (
          <div key={fact.title}>
            <dt>{write(fact.title)}</dt>
            <dd>
              {fact.title === "dashboard.danger_state" && danger.ended ? (
                write("dashboard.danger_state.Ended")
              ) : (
                <FactValue {...fact} />
              )}
            </dd>
          </div>
        ))}
    </dl>
  );
}
