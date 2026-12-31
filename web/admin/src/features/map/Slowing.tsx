import { useQuery } from "@tanstack/react-query";
import { readLive } from "@/shared/session.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { type Column, Notice, Table } from "@/shared/ui/basics.tsx";
import { Group } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";

export interface SpeedGroup {
  passes: number;
  speedKmh: number | null;
  dropKmh: number | null;
}

export interface KindSpeed {
  name: string;
  rides: number;
  warned: SpeedGroup;
  silent: SpeedGroup;
}

export interface RideSpeeds {
  from: string;
  comparison: {
    effect: "TooEarly" | "Slower" | "NoDifference" | "Faster";
    difference: number | null;
    margin: number | null;
  };
  leastPasses: number;
  leastKinds: number;
  hasEnoughKinds: boolean;
  warned: SpeedGroup;
  late: SpeedGroup;
  silent: SpeedGroup;
  vehicles: KindSpeed[];
  phones: KindSpeed[];
}

const tones = { TooEarly: "warn", Slower: "good", NoDifference: "warn", Faster: "bad" } as const;

export function Slowing() {
  const { write, language } = useTexts();
  const speeds = useQuery({
    queryKey: ["ride-speeds"],
    queryFn: () => readLive<RideSpeeds>("/admin/ride-speeds"),
  });
  const number = new Intl.NumberFormat(language, { maximumFractionDigits: 1 });
  const kmh = (value: number | null) =>
    value === null
      ? write("dashboard.not_measured")
      : write("dashboard.kmh", { count: number.format(value) });
  const groups: Column<SpeedGroup & { title: TextKey }>[] = [
    { title: "dashboard.slowing_group", show: ({ title }) => write(title) },
    { title: "dashboard.passed_dangers", show: ({ passes }) => number.format(passes) },
    { title: "dashboard.speed_before", show: ({ speedKmh }) => kmh(speedKmh) },
    { title: "dashboard.slowed_by", show: ({ dropKmh }) => kmh(dropKmh) },
  ];
  const kinds = (title: TextKey, name: (kind: KindSpeed) => string): Column<KindSpeed>[] => [
    { title, show: name },
    { title: "dashboard.rides", show: ({ rides }) => number.format(rides) },
    { title: "dashboard.slowed_with", show: ({ warned }) => kmh(warned.dropKmh) },
    { title: "dashboard.slowed_without", show: ({ silent }) => kmh(silent.dropKmh) },
  ];

  return (
    <Group title={write("dashboard.slowing")} help={write("dashboard.slowing_help")}>
      <Loaded query={speeds}>
        {({
          comparison,
          leastPasses,
          leastKinds,
          hasEnoughKinds,
          warned,
          late,
          silent,
          vehicles,
          phones,
        }) => (
          <>
            <Notice tone={tones[comparison.effect]}>
              {write(`dashboard.effect.${comparison.effect}`, {
                least: number.format(leastPasses),
                difference: number.format(Math.abs(comparison.difference ?? 0)),
                margin: number.format(comparison.margin ?? 0),
              })}
            </Notice>
            {!hasEnoughKinds && (
              <Notice tone="warn">
                {write("dashboard.few_kinds", { least: number.format(leastKinds) })}
              </Notice>
            )}
            <Table
              label={write("dashboard.slowing_group")}
              rows={[
                { ...warned, title: "dashboard.slowing_with" },
                { ...late, title: "dashboard.slowing_late" },
                { ...silent, title: "dashboard.slowing_without" },
              ]}
              columns={groups}
              keyOf={({ title }) => title}
              empty="dashboard.no_kinds"
            />
            <Table
              label={write("dashboard.by_vehicle")}
              rows={vehicles}
              columns={kinds("dashboard.vehicle_kind", ({ name }) =>
                write(`dashboard.vehicle.${name}` as TextKey),
              )}
              keyOf={({ name }) => name}
              empty="dashboard.no_kinds"
            />
            <Table
              label={write("dashboard.by_phone")}
              rows={phones}
              columns={kinds("dashboard.phone_kind", ({ name }) => name)}
              keyOf={({ name }) => name}
              empty="dashboard.no_kinds"
            />
          </>
        )}
      </Loaded>
    </Group>
  );
}
