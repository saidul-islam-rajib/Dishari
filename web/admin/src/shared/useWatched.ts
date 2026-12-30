import { type QueryKey, useQuery } from "@tanstack/react-query";
import { usePublicSettings } from "./publicSettings.ts";
import { read, readSupport } from "./session.ts";

const second = 1000;

export function useWatched<T>(queryKey: QueryKey, path: string, everySetting: string) {
  const settings = usePublicSettings();
  const seconds = Number(settings.data?.[everySetting]);

  return useQuery({
    queryKey,
    queryFn: () => readSupport<T>(path),
    refetchInterval: seconds > 0 && seconds * second,
    refetchIntervalInBackground: true,
  });
}

export function useOwnId() {
  return useQuery({ queryKey: ["account"], queryFn: () => read<{ id: string }>("/account") }).data?.id;
}
