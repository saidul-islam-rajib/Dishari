import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog, showMoment } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Badge, RowCard } from "@/shared/ui/layout.tsx";
import { useChange } from "@/shared/useChange.ts";
import { type Condition, conditionsKey, conditionsPath } from "./dangers.ts";
import { numberOf } from "./pins.ts";

type Step = "switch_on" | "switch_longer" | "switch_off";

interface Work {
  step: Step;
  condition: Condition;
}

export function ConditionCards({ conditions }: { conditions: Condition[] }) {
  const { write, language } = useTexts();
  const canChange = useIsAllowed("conditions.change");
  const [work, setWork] = useState<Work>();
  const nameOf = ({ key, texts }: Condition) => (texts[language] ?? texts.en)?.name ?? key;

  return (
    <>
      {conditions.map((condition) => (
        <RowCard
          key={condition.key}
          title={nameOf(condition)}
          state={
            <Badge tone={condition.on ? "warn" : "quiet"}>
              {condition.on && condition.endsAt
                ? write("dashboard.condition_on_until", { time: showMoment(condition.endsAt, language) })
                : write("dashboard.condition_off")}
            </Badge>
          }
          actions={
            canChange &&
            (condition.on ? (["switch_longer", "switch_off"] as const) : (["switch_on"] as const)).map(
              (step) => (
                <Button
                  key={step}
                  look="plain"
                  aria-label={write(`dashboard.${step}_named`, { target: nameOf(condition) })}
                  onClick={() => setWork({ step, condition })}
                >
                  {write(`dashboard.${step}`)}
                </Button>
              ),
            )
          }
        />
      ))}
      {work && <SwitchDialog work={work} name={nameOf(work.condition)} onClose={() => setWork(undefined)} />}
    </>
  );
}

interface SwitchDialogProps {
  work: Work;
  name: string;
  onClose: () => void;
}

function SwitchDialog({ work: { step, condition }, name, onClose }: SwitchDialogProps) {
  const { write } = useTexts();
  const change = useChange(conditionsKey);
  const isOn = step !== "switch_off";
  const { minimum, maximum } = condition.minutes;

  async function save({ minutes, reason }: FormValues) {
    await change(() =>
      callLive("PUT", conditionsPath, {
        key: condition.key,
        on: isOn,
        minutes: numberOf(minutes),
        version: condition.version,
        reason,
      }),
    );
    onClose();
  }

  return (
    <Dialog title={write(`dashboard.${step}_named`, { target: name })} onClose={onClose}>
      <Form action={`dashboard.${step}`} send={save} onCancel={onClose}>
        {isOn && (
          <Field
            name="minutes"
            label={write("dashboard.condition_minutes")}
            help={write("dashboard.between", { minimum, maximum })}
            type="number"
            step={1}
            value={String(condition.minutes.default)}
          />
        )}
        <ReasonField />
      </Form>
    </Dialog>
  );
}
