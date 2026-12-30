import { callLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Form, type FormValues, ReasonField, Tick } from "@/shared/ui/form.tsx";
import { Empty } from "@/shared/ui/layout.tsx";
import { Panel } from "@/shared/ui/Panel.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  type Danger,
  type DangerPoint,
  type DangerType,
  dangersKey,
  dangersPath,
  metresBetween,
  useDangerTexts,
} from "./dangers.ts";

const mostShown = 10;

interface MergePanelProps {
  danger: Danger;
  types: DangerType[];
  points: DangerPoint[];
  chosen: string[];
  onToggle: (id: string) => void;
  onClose: () => void;
}

export function MergePanel({ danger, types, points, chosen, onToggle, onClose }: MergePanelProps) {
  const { write } = useTexts();
  const { nameDanger } = useDangerTexts(types);
  const change = useChange(dangersKey);
  const others = points
    .filter(({ id }) => id !== danger.id)
    .map((point) => ({ ...point, metres: metresBetween(danger.details.place, point) }))
    .sort((one, other) => one.metres - other.metres);
  const listed = others.filter(({ id }, index) => index < mostShown || chosen.includes(id));

  async function merge({ reason }: FormValues) {
    await change(() =>
      callLive("POST", `${dangersPath}/merge`, {
        id: danger.id,
        version: danger.version,
        others: others.filter(({ id }) => chosen.includes(id)).map(({ id, version }) => ({ id, version })),
        reason,
      }),
    );
    onClose();
  }

  return (
    <Panel title={write("dashboard.merge")} help={write("dashboard.merge_help")}>
      {others.length === 0 && <Empty>{write("dashboard.merge_none")}</Empty>}
      <Form action="dashboard.merge" send={merge} onCancel={onClose}>
        {others.length > 0 && (
          <fieldset>
            <legend>{write("dashboard.nearest")}</legend>
            {listed.map(({ id, type, latitude, longitude, metres }) => (
              <Tick
                key={id}
                isChecked={chosen.includes(id)}
                onChange={() => onToggle(id)}
                label={write("dashboard.metres_away", {
                  target: nameDanger(type, latitude, longitude),
                  metres: Math.round(metres),
                })}
              />
            ))}
          </fieldset>
        )}
        <ReasonField />
      </Form>
    </Panel>
  );
}
