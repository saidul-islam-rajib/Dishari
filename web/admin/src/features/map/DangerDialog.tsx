import { type ReactNode, useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callLive } from "@/shared/session.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Loaded, Moment } from "@/shared/ui/basics.tsx";
import { Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  type Danger,
  type DangerType,
  dangersKey,
  dangersPath,
  useDanger,
  useDangerTexts,
} from "./dangers.ts";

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
  onChange: (danger: Danger) => void;
  onClose: () => void;
}

export function DangerDialog({ id, types, onChange, onClose }: DangerDialogProps) {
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
            <Steps danger={found} types={types} onChange={() => onChange(found)} />
          </>
        )}
      </Loaded>
      <div className="actions">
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
  onChange: () => void;
}

function Steps({ danger, types, onChange }: StepsProps) {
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
      <Button onClick={onChange}>{write("dashboard.change")}</Button>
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
  const { nameType, nameDirection } = useDangerTexts(types);
  const { details } = danger;
  const facts: [TextKey, ReactNode][] = [
    ["dashboard.danger_type", nameType(details.type)],
    ["dashboard.danger_state", write(`dashboard.danger_state.${danger.ended ? "Ended" : danger.state}`)],
    ["dashboard.warning", write(danger.warns ? "dashboard.warns" : "dashboard.warns_not")],
    ["dashboard.confirmation", write(`dashboard.confirmation.${danger.confirmation}`)],
    ["dashboard.last_confirmed", <Moment key="at" at={danger.confirmedAt} />],
    ["dashboard.direction", nameDirection(details.direction)],
    ["dashboard.road", write(`dashboard.road.${details.road}`)],
    ["dashboard.height", write(`dashboard.height.${details.height}`)],
    ["dashboard.near_other_road", details.nearOtherRoad && write("dashboard.yes")],
    ["dashboard.depth_cm", details.size?.depthCm],
    ["dashboard.width_cm", details.size?.widthCm],
    ["dashboard.length_cm", details.size?.lengthCm],
    ["dashboard.sharp_edge", details.size?.sharpEdge && write("dashboard.yes")],
    ["dashboard.filled", danger.filled && write("dashboard.yes")],
    ["dashboard.ends_at", danger.endsAt && <Moment key="ends" at={danger.endsAt} />],
    ["dashboard.recheck_at", danger.recheckAt && <Moment key="recheck" at={danger.recheckAt} />],
    ["dashboard.source", write(`dashboard.source.${details.source}`)],
    ["dashboard.note", details.note],
  ];

  return (
    <dl className="facts">
      {facts
        .filter(([, value]) => value)
        .map(([title, value]) => (
          <div key={title}>
            <dt>{write(title)}</dt>
            <dd>{value}</dd>
          </div>
        ))}
    </dl>
  );
}
