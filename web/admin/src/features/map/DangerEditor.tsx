import { useState } from "react";
import { callLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Panel } from "@/shared/ui/Panel.tsx";
import { useChange } from "@/shared/useChange.ts";
import { DangerFields, readDanger } from "./DangerFields.tsx";
import {
  type Danger,
  type DangerDetails,
  type DangerType,
  dangersKey,
  dangersPath,
  sources,
} from "./dangers.ts";
import type { Pins } from "./pins.ts";

interface DangerEditorProps {
  danger?: Danger | undefined;
  types: DangerType[];
  pins: Pins;
  onClose: () => void;
}

export function DangerEditor({ danger, types, pins, onClose }: DangerEditorProps) {
  const { write } = useTexts();
  const change = useChange(dangersKey);
  const [id] = useState(() => danger?.id ?? crypto.randomUUID());
  const [version] = useState(danger?.version);
  const placed = types.filter(({ type }) => type.placed);
  const [chosen, setChosen] = useState(danger?.details.type ?? placed[0]?.type.key ?? "");
  const details = danger?.details;
  const title = write(danger ? "dashboard.change_danger" : "dashboard.add_danger");

  async function save(given: FormValues) {
    const wanted = {
      ...readDanger(given, types, chosen, pins.pins[0]),
      source: given.source as DangerDetails["source"],
    };
    await change(() =>
      danger
        ? callLive("PUT", dangersPath, { id, danger: wanted, version, reason: given.reason })
        : callLive("POST", dangersPath, { id, danger: wanted, reason: given.reason }),
    );
    onClose();
  }

  return (
    <Panel title={title}>
      <Form action="dashboard.save" send={save} onCancel={onClose}>
        <DangerFields types={types} chosen={chosen} onChoose={setChosen} details={details} pins={pins} />
        <Field
          name="source"
          label={write("dashboard.source")}
          value={details?.source}
          choices={sources.map((source) => ({ value: source, label: write(`dashboard.source.${source}`) }))}
        />
        <ReasonField />
      </Form>
    </Panel>
  );
}
