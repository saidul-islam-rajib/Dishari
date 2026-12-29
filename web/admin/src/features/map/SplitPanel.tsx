import { useState } from "react";
import { callLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { useChange } from "@/shared/useChange.ts";
import { placeStep, sizes, sizeTitles } from "./DangerEditor.tsx";
import { type Danger, dangersKey, dangersPath } from "./dangers.ts";
import { Panel } from "./Panel.tsx";
import { emptyPin, numberOf, type Pins } from "./pins.ts";

const fewestParts = 2;

interface SplitPanelProps {
  danger: Danger;
  pins: Pins;
  onClose: () => void;
}

export function SplitPanel({ danger, pins, onClose }: SplitPanelProps) {
  const { write } = useTexts();
  const change = useChange(dangersKey);
  const [keys, setKeys] = useState(() => pins.pins.map((_, index) => index));
  const { details, version } = danger;

  function addPart() {
    pins.add(emptyPin);
    setKeys((before) => [...before, Math.max(...before) + 1]);
  }

  function removePart(index: number) {
    pins.remove(index);
    setKeys((before) => before.filter((_, at) => at !== index));
  }

  async function split(given: FormValues) {
    const parts = pins.pins.map(({ latitude, longitude }, index) => ({
      ...details,
      place: { latitude: numberOf(latitude), longitude: numberOf(longitude) },
      size: details.size && {
        ...details.size,
        ...Object.fromEntries(sizes.map((name) => [name, numberOf(given[`parts[${index}].${name}`])])),
      },
    }));
    await change(() =>
      callLive("POST", `${dangersPath}/split`, { id: danger.id, version, parts, reason: given.reason }),
    );
    onClose();
  }

  return (
    <Panel title={write("dashboard.split")} help={write("dashboard.split_help")}>
      <Form action="dashboard.split" send={split} onCancel={onClose}>
        {pins.pins.map((pin, index) => (
          <fieldset key={keys[index]}>
            <legend>{write("dashboard.part", { number: index + 1 })}</legend>
            <label className="check">
              <input
                type="radio"
                name="active"
                checked={pins.active === index}
                onChange={() => pins.setActive(index)}
              />
              {write("dashboard.map_moves")}
            </label>
            <div className="filters">
              {(["latitude", "longitude"] as const).map((name) => (
                <Field
                  key={name}
                  name={`parts[${index}].place.${name}`}
                  label={write(`dashboard.${name}`)}
                  type="number"
                  step={placeStep}
                  value={pin[name]}
                  onChange={(value) => pins.change(index, { [name]: value })}
                />
              ))}
              {details.size &&
                sizes.map((name) => (
                  <Field
                    key={name}
                    name={`parts[${index}].${name}`}
                    label={write(sizeTitles[name])}
                    type="number"
                    step={1}
                    value={details.size?.[name]?.toString()}
                  />
                ))}
            </div>
            {pins.pins.length > fewestParts && (
              <Button look="plain" onClick={() => removePart(index)}>
                {write("dashboard.remove_part", { number: index + 1 })}
              </Button>
            )}
          </fieldset>
        ))}
        <Button look="plain" onClick={addPart}>
          {write("dashboard.add_part")}
        </Button>
        <ReasonField />
      </Form>
    </Panel>
  );
}
