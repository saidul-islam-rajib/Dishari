import { useQuery } from "@tanstack/react-query";
import { readLive } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { type Column, Loaded, Page, Table } from "@/shared/ui/basics.tsx";
import { Slowing } from "./Slowing.tsx";

export interface RideWeek {
  from: string;
  rides: number;
  failedRides: number;
  minutes: number;
  pausedSeconds: number;
  noMapSeconds: number;
  warnings: number;
  repeats: number;
  late: number;
  beeps: number;
  failures: number;
  batteryPercentAnHour: number | null;
}

const secondsInMinute = 60;

export function RidesPage() {
  const { write, language } = useTexts();
  const weeks = useQuery({
    queryKey: ["ride-weeks"],
    queryFn: () => readLive<RideWeek[]>("/admin/ride-weeks"),
  });
  const number = new Intl.NumberFormat(language, { maximumFractionDigits: 1 });
  const share = new Intl.NumberFormat(language, { style: "percent", maximumFractionDigits: 1 });
  const day = new Intl.DateTimeFormat(language, { dateStyle: "medium", timeZone: "UTC" });
  const columns: Column<RideWeek>[] = [
    { title: "dashboard.week_from", show: ({ from }) => day.format(new Date(from)) },
    { title: "dashboard.rides", show: ({ rides }) => number.format(rides) },
    {
      title: "dashboard.failed_rides",
      show: ({ rides, failedRides }) =>
        write("dashboard.count_and_share", {
          count: number.format(failedRides),
          share: share.format(failedRides / rides),
        }),
    },
    { title: "dashboard.ride_minutes", show: ({ minutes }) => number.format(minutes) },
    {
      title: "dashboard.given_warnings",
      show: ({ warnings, repeats, late }) => number.format(warnings + repeats + late),
    },
    { title: "dashboard.replaced_warnings", show: ({ beeps }) => number.format(beeps) },
    { title: "dashboard.lost_warnings", show: ({ failures }) => number.format(failures) },
    {
      title: "dashboard.paused_minutes",
      show: ({ pausedSeconds }) => number.format(pausedSeconds / secondsInMinute),
    },
    {
      title: "dashboard.no_map_minutes",
      show: ({ noMapSeconds }) => number.format(noMapSeconds / secondsInMinute),
    },
    {
      title: "dashboard.battery_an_hour",
      show: ({ batteryPercentAnHour }) =>
        batteryPercentAnHour === null
          ? write("dashboard.not_measured")
          : write("dashboard.percent", { count: number.format(batteryPercentAnHour) }),
    },
  ];

  return (
    <Page title={write("dashboard.rides")} help={write("dashboard.rides_help")}>
      <Loaded query={weeks}>
        {(known) => (
          <Table
            label={write("dashboard.rides")}
            rows={known}
            columns={columns}
            keyOf={({ from }) => from}
            empty="dashboard.no_rides"
          />
        )}
      </Loaded>
      <Slowing />
    </Page>
  );
}
