import { type QueryKey, useQueryClient } from "@tanstack/react-query";

export function useChange(...changed: QueryKey[]) {
  const queries = useQueryClient();
  const reload = () => Promise.all(changed.map((queryKey) => queries.invalidateQueries({ queryKey })));

  return async <T>(work: () => Promise<T>): Promise<T> => {
    try {
      return await work();
    } finally {
      void reload();
    }
  };
}
