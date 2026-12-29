import { callLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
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
import { Panel } from "./Panel.tsx";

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
      {others.length === 0 && <p className="empty">{write("dashboard.merge_none")}</p>}
      <Form action="dashboard.merge" send={merge} onCancel={onClose}>
        {others.length > 0 && (
          <fieldset>
            <legend>{write("dashboard.nearest")}</legend>
            {listed.map(({ id, type, latitude, longitude, metres }) => (
              <label key={id} className="check">
                <input type="checkbox" checked={chosen.includes(id)} onChange={() => onToggle(id)} />
                {write("dashboard.metres_away", {
                  target: nameDanger(type, latitude, longitude),
                  metres: Math.round(metres),
                })}
              </label>
            ))}
          </fieldset>
        )}
        <ReasonField />
      </Form>
    </Panel>
  );
}
