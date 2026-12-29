import { ApiError } from "@/shared/api.ts";
import { useTexts } from "@/shared/texts.ts";
import { Check, Field, type FormValues } from "@/shared/ui/form.tsx";
import { type DangerDetails, heights, type KnownType, lanes, roads, useDangerTexts } from "./dangers.ts";
import { emptyPin, numberOf, type Pin, type Pins } from "./pins.ts";

export const placeStep = 0.00001;
const badRequest = 400;
export const sizes = ["depthCm", "widthCm", "lengthCm"] as const;

export const sizeTitles = {
  depthCm: "dashboard.depth_cm",
  widthCm: "dashboard.width_cm",
  lengthCm: "dashboard.length_cm",
} as const;

const isSizedType = (types: KnownType[], chosen: string) =>
  types.some(({ type }) => type.placed && type.key === chosen && type.sized);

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

export function readDanger(given: FormValues, types: KnownType[], chosen: string, pin: Pin = emptyPin) {
  return {
    type: chosen,
    place: { latitude: numberOf(pin.latitude), longitude: numberOf(pin.longitude) },
    direction: readDirection(pin),
    lane: (given.lane || null) as DangerDetails["lane"],
    road: given.road as DangerDetails["road"],
    height: given.height as DangerDetails["height"],
    nearOtherRoad: given.nearOtherRoad === "true",
    size: isSizedType(types, chosen)
      ? {
          depthCm: numberOf(given.depthCm),
          widthCm: numberOf(given.widthCm),
          lengthCm: numberOf(given.lengthCm),
          sharpEdge: given.sharpEdge === "true",
        }
      : null,
    chosenLevel: given.chosenLevel || null,
    note: given.note || null,
  };
}

interface DangerFieldsProps {
  types: KnownType[];
  chosen: string;
  onChoose: (type: string) => void;
  details?: Partial<DangerDetails> | undefined;
  pins: Pins;
}

export function DangerFields({ types, chosen, onChoose, details, pins }: DangerFieldsProps) {
  const { write } = useTexts();
  const { nameType, nameDirection } = useDangerTexts(types);
  const pin = pins.pins[0] ?? emptyPin;

  return (
    <>
      <Field
        name="type"
        label={write("dashboard.danger_type")}
        value={chosen}
        onChange={onChoose}
        choices={types
          .filter(({ type }) => type.placed)
          .map(({ type: { key } }) => ({ value: key, label: nameType(key) }))}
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
          <Field
            name="lane"
            label={write("dashboard.lane")}
            help={write("dashboard.lane_help")}
            value={details?.lane ?? ""}
            choices={(["", ...lanes] as const).map((lane) => ({
              value: lane,
              label: write(`dashboard.lane.${lane}`),
            }))}
          />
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
      {isSizedType(types, chosen) && (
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
        name="note"
        label={write("dashboard.note")}
        help={write("dashboard.note_help")}
        value={details?.note ?? ""}
        isLong
      />
    </>
  );
}
