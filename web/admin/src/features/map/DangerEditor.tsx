import { useEffect, useRef, useState } from "react";
import { ApiError } from "@/shared/api.ts";
import { callLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Check, Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  type Danger,
  type DangerDetails,
  type DangerType,
  dangersKey,
  dangersPath,
  heights,
  roads,
  sources,
  useDangerTexts,
} from "./dangers.ts";
import { emptyPin, numberOf, type Pin, type Pins } from "./pins.ts";

export const placeStep = 0.00001;
const badRequest = 400;
const sizes = ["depthCm", "widthCm", "lengthCm"] as const;

export const sizeTitles = {
  depthCm: "dashboard.depth_cm",
  widthCm: "dashboard.width_cm",
  lengthCm: "dashboard.length_cm",
} as const;

interface DangerEditorProps {
  danger?: Danger | undefined;
  types: DangerType[];
  pins: Pins;
  onClose: () => void;
}

function readDirection({ direction, isBothDirections }: Pin) {
  if (isBothDirections) {
    return null;
  }

  const degrees = numberOf(direction);

  if (degrees === null) {
    throw new ApiError(badRequest, [{ code: "request.required", field: "direction" }]);
  }

  return Math.round(degrees);
}

export function DangerEditor({ danger, types, pins, onClose }: DangerEditorProps) {
  const { write } = useTexts();
  const { nameType, nameDirection } = useDangerTexts(types);
  const change = useChange(dangersKey);
  const heading = useRef<HTMLHeadingElement>(null);
  const [id] = useState(() => danger?.id ?? crypto.randomUUID());
  const [version] = useState(danger?.version);
  const placed = types.filter(({ type }) => type.placed);
  const [chosen, setChosen] = useState(danger?.details.type ?? placed[0]?.type.key ?? "");
  const isSized = placed.some(({ type }) => type.key === chosen && type.sized);
  const pin = pins.pins[0] ?? emptyPin;
  const details = danger?.details;
  const title = write(danger ? "dashboard.change_danger" : "dashboard.add_danger");

  useEffect(() => heading.current?.focus(), []);

  async function save(given: FormValues) {
    const wanted = {
      type: chosen,
      place: { latitude: numberOf(pin.latitude), longitude: numberOf(pin.longitude) },
      direction: readDirection(pin),
      road: given.road as DangerDetails["road"],
      height: given.height as DangerDetails["height"],
      nearOtherRoad: given.nearOtherRoad === "true",
      size: isSized
        ? {
            depthCm: numberOf(given.depthCm),
            widthCm: numberOf(given.widthCm),
            lengthCm: numberOf(given.lengthCm),
            sharpEdge: given.sharpEdge === "true",
          }
        : null,
      chosenLevel: given.chosenLevel || null,
      source: given.source as DangerDetails["source"],
      note: given.note || null,
    };
    await change(() =>
      danger
        ? callLive("PUT", dangersPath, { id, danger: wanted, version, reason: given.reason })
        : callLive("POST", dangersPath, { id, danger: wanted, reason: given.reason }),
    );
    onClose();
  }

  return (
    <section className="card" aria-label={title}>
      <h2 ref={heading} tabIndex={-1}>
        {title}
      </h2>
      <Form action="dashboard.save" send={save} onCancel={onClose}>
        <Field
          name="type"
          label={write("dashboard.danger_type")}
          value={chosen}
          onChange={setChosen}
          choices={placed.map(({ type: { key } }) => ({ value: key, label: nameType(key) }))}
        />
        <p className="help">{write("dashboard.choose_place")}</p>
        <div className="filters">
          {(["latitude", "longitude"] as const).map((name) => (
            <Field
              key={name}
              name={name}
              label={write(`dashboard.${name}`)}
              type="number"
              step={placeStep}
              value={pin[name]}
              onChange={(value) => pins.change(0, { [name]: value })}
            />
          ))}
        </div>
        <Check
          name="isBothDirections"
          label={write("dashboard.warns_both_directions")}
          isChecked={pin.isBothDirections}
          onChange={(isBothDirections) => pins.change(0, { isBothDirections })}
        />
        {!pin.isBothDirections && (
          <>
            <Field
              name="direction"
              label={write("dashboard.direction")}
              help={write("dashboard.direction_help")}
              type="number"
              step={1}
              value={pin.direction}
              onChange={(direction) => pins.change(0, { direction })}
            />
            <output className="help">
              {numberOf(pin.direction) !== null && nameDirection(numberOf(pin.direction))}
            </output>
          </>
        )}
        <div className="filters">
          <Field
            name="road"
            label={write("dashboard.road")}
            value={details?.road}
            choices={roads.map((road) => ({ value: road, label: write(`dashboard.road.${road}`) }))}
          />
          <Field
            name="height"
            label={write("dashboard.height")}
            value={details?.height}
            choices={heights.map((height) => ({ value: height, label: write(`dashboard.height.${height}`) }))}
          />
        </div>
        <Check
          name="nearOtherRoad"
          label={write("dashboard.near_other_road")}
          help={write("dashboard.near_other_road_help")}
          isChecked={details?.nearOtherRoad ?? false}
        />
        {isSized && (
          <fieldset>
            <legend>{write("dashboard.size")}</legend>
            <p className="help">{write("dashboard.size_help")}</p>
            <div className="filters">
              {sizes.map((name) => (
                <Field
                  key={name}
                  name={name}
                  label={write(sizeTitles[name])}
                  type="number"
                  step={1}
                  value={details?.size?.[name]?.toString()}
                />
              ))}
            </div>
            <Check
              name="sharpEdge"
              label={write("dashboard.sharp_edge")}
              isChecked={details?.size?.sharpEdge ?? false}
            />
            <Field
              name="chosenLevel"
              label={write("dashboard.level")}
              help={write("dashboard.level_help")}
              value={details?.chosenLevel ?? ""}
              choices={(["", "Serious", "Ignorable"] as const).map((level) => ({
                value: level,
                label: write(`dashboard.level.${level}`),
              }))}
            />
          </fieldset>
        )}
        <Field
          name="source"
          label={write("dashboard.source")}
          value={details?.source}
          choices={sources.map((source) => ({ value: source, label: write(`dashboard.source.${source}`) }))}
        />
        <Field
          name="note"
          label={write("dashboard.note")}
          help={write("dashboard.note_help")}
          value={details?.note ?? ""}
          isLong
        />
        <ReasonField />
      </Form>
    </section>
  );
}
