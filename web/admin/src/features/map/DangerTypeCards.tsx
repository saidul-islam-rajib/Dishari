import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog } from "@/shared/ui/basics.tsx";
import { Check, Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Sign } from "@/shared/ui/Icon.tsx";
import { Help, OnOff, RowCard } from "@/shared/ui/layout.tsx";
import { useChange } from "@/shared/useChange.ts";
import { type DangerType, dangersKey, dangerTypesPath } from "./dangers.ts";
import { numberOf } from "./pins.ts";

export function DangerTypeCards({ types }: { types: DangerType[] }) {
  const { write, language } = useTexts();
  const canChange = useIsAllowed("danger_types.change");
  const [chosen, setChosen] = useState<DangerType>();
  const textsOf = ({ type: { key, texts } }: DangerType) =>
    texts[language] ?? texts.en ?? { name: key, warning: "", several: null };

  return (
    <>
      {types.map((type) => {
        const { name, warning, several } = textsOf(type);
        const { endsAfterMinutes: minutes, recheckAfterHours: hours } = type;

        return (
          <RowCard
            key={type.type.key}
            title={name}
            sign={<Sign type={type.type.key} name={name} isQuiet={!type.type.on} />}
            about={
              <>
                <p>{warning}</p>
                {several && <p>{several}</p>}
                <Help>
                  {[
                    minutes !== null && write("dashboard.ends_after", { minutes }),
                    hours !== null && write("dashboard.recheck_after", { hours }),
                    type.closedByVisit && write("dashboard.closed_by_visit"),
                  ]
                    .filter(Boolean)
                    .join(" ")}
                </Help>
              </>
            }
            state={<OnOff isOn={type.type.on} />}
            actions={
              canChange && (
                <Button
                  look="plain"
                  aria-label={write("dashboard.change_named", { target: name })}
                  onClick={() => setChosen(type)}
                >
                  {write("dashboard.change")}
                </Button>
              )
            }
          />
        );
      })}
      {chosen && (
        <ChangeType type={chosen} name={textsOf(chosen).name} onClose={() => setChosen(undefined)} />
      )}
    </>
  );
}

interface ChangeTypeProps {
  type: DangerType;
  name: string;
  onClose: () => void;
}

function ChangeType({ type, name, onClose }: ChangeTypeProps) {
  const { write } = useTexts();
  const change = useChange(dangersKey);
  const times = [
    {
      name: "endsAfterMinutes",
      label: write("dashboard.ends_after_minutes"),
      value: type.endsAfterMinutes,
      limits: type.endsAfterLimits,
    },
    {
      name: "recheckAfterHours",
      label: write("dashboard.recheck_after_hours"),
      value: type.recheckAfterHours,
      limits: type.recheckAfterLimits,
    },
  ];

  async function save({ on, endsAfterMinutes, recheckAfterHours, reason }: FormValues) {
    await change(() =>
      callLive("PUT", dangerTypesPath, {
        key: type.type.key,
        on: on === "true",
        endsAfterMinutes: numberOf(endsAfterMinutes),
        recheckAfterHours: numberOf(recheckAfterHours),
        version: type.version,
        reason,
      }),
    );
    onClose();
  }

  return (
    <Dialog title={write("dashboard.change_named", { target: name })} onClose={onClose}>
      <Form action="dashboard.save" send={save} onCancel={onClose}>
        <Check
          name="on"
          label={write("dashboard.type_switch")}
          help={write("dashboard.type_off_help")}
          isChecked={type.type.on}
        />
        {times.map(
          ({ limits, value, ...field }) =>
            limits && (
              <Field
                key={field.name}
                {...field}
                type="number"
                step={1}
                value={value?.toString()}
                help={write("dashboard.between", { minimum: limits.minimum, maximum: limits.maximum })}
              />
            ),
        )}
        <ReasonField />
      </Form>
    </Dialog>
  );
}
