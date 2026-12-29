import type { ReactNode } from "react";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Loaded, Moment } from "@/shared/ui/basics.tsx";
import { type Danger, type DangerType, useDanger, useDangerTexts } from "./dangers.ts";

interface DangerDialogProps {
  id: string;
  types: DangerType[];
  onClose: () => void;
}

export function DangerDialog({ id, types, onClose }: DangerDialogProps) {
  const { write } = useTexts();
  const danger = useDanger(id);
  const { nameDanger } = useDangerTexts(types);
  const details = danger.data?.details;
  const title = details
    ? nameDanger(details.type, details.place.latitude, details.place.longitude)
    : write("dashboard.loading");

  return (
    <Dialog title={title} onClose={onClose} isWide>
      <Loaded query={danger}>{(found) => <Facts danger={found} types={types} />}</Loaded>
      <div className="actions">
        <Button look="plain" onClick={onClose}>
          {write("dashboard.close")}
        </Button>
      </div>
    </Dialog>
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
