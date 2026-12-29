import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Moment } from "@/shared/ui/basics.tsx";
import { type DangerFacts, type DangerType, useDangerTexts } from "./dangers.ts";

export interface Fact {
  title: TextKey;
  value: string | number | false | null | undefined;
  isMoment?: boolean;
}

export function useFacts(types: DangerType[]) {
  const { write } = useTexts();
  const { nameType, nameDirection } = useDangerTexts(types);
  const yes = (is: boolean | undefined) => is && write("dashboard.yes");

  return ({ details, ...facts }: DangerFacts): Fact[] => [
    { title: "dashboard.danger_type", value: nameType(details.type) },
    { title: "dashboard.danger_state", value: write(`dashboard.danger_state.${facts.state}`) },
    { title: "dashboard.confirmation", value: write(`dashboard.confirmation.${facts.confirmation}`) },
    { title: "dashboard.last_confirmed", value: facts.confirmedAt, isMoment: true },
    { title: "dashboard.latitude", value: details.place.latitude },
    { title: "dashboard.longitude", value: details.place.longitude },
    { title: "dashboard.direction", value: nameDirection(details.direction) },
    { title: "dashboard.lane", value: write(`dashboard.lane.${details.lane ?? ""}`) },
    { title: "dashboard.road", value: write(`dashboard.road.${details.road}`) },
    { title: "dashboard.height", value: write(`dashboard.height.${details.height}`) },
    { title: "dashboard.near_other_road", value: yes(details.nearOtherRoad) },
    { title: "dashboard.depth_cm", value: details.size?.depthCm },
    { title: "dashboard.width_cm", value: details.size?.widthCm },
    { title: "dashboard.length_cm", value: details.size?.lengthCm },
    { title: "dashboard.sharp_edge", value: yes(details.size?.sharpEdge) },
    {
      title: "dashboard.level",
      value: details.chosenLevel && write(`dashboard.level.${details.chosenLevel}`),
    },
    { title: "dashboard.filled", value: yes(facts.filled) },
    { title: "dashboard.ends_at", value: facts.endsAt, isMoment: true },
    { title: "dashboard.source", value: write(`dashboard.source.${details.source}`) },
    { title: "dashboard.note", value: details.note },
  ];
}

export function FactValue({ value, isMoment }: Fact) {
  const { write } = useTexts();

  if (!value) {
    return write("dashboard.fact_empty");
  }

  return isMoment ? <Moment at={String(value)} /> : value;
}
