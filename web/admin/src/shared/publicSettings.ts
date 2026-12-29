import { useQuery } from "@tanstack/react-query";
import { read } from "./session.ts";

const refreshEvery = 30_000;

export const usePublicSettings = () =>
  useQuery({
    queryKey: ["public-settings"],
    queryFn: () => read<Record<string, string>>("/settings"),
    refetchInterval: refreshEvery,
  });
