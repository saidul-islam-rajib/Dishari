import { type QueryKey, useInfiniteQuery } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { addValues, type PageOf } from "../api.ts";
import { read } from "../session.ts";
import { useTexts } from "../texts.ts";
import { Button, Problems } from "./basics.tsx";
import { Loaded } from "./states.tsx";

interface PagedOptions<T> {
  queryKey: QueryKey;
  path: string;
  filter?: Record<string, string>;
  from: string;
  idOf: (row: T) => string | number;
  load?: typeof read;
}

export function usePaged<T>({ queryKey, path, filter = {}, from, idOf, load = read }: PagedOptions<T>) {
  return useInfiniteQuery({
    queryKey: [...queryKey, filter],
    queryFn: ({ pageParam }) => load<PageOf<T>>(addValues(path, { ...filter, [from]: pageParam })),
    initialPageParam: null as string | number | null,
    getNextPageParam: ({ items, hasMore }) => {
      const last = items.at(-1);
      return hasMore && last ? idOf(last) : null;
    },
    select: ({ pages }) => pages.flatMap((page) => page.items),
  });
}

interface PagedProps<T> {
  query: ReturnType<typeof usePaged<T>>;
  children: (rows: T[]) => ReactNode;
}

export function Paged<T>({ query, children }: PagedProps<T>) {
  const { write } = useTexts();

  return (
    <Loaded query={query}>
      {(rows) => (
        <>
          {children(rows)}
          {query.isFetchNextPageError && <Problems error={query.error} />}
          {query.hasNextPage && (
            <div className="more">
              <Button look="plain" isBusy={query.isFetchingNextPage} onClick={() => query.fetchNextPage()}>
                {write("dashboard.show_more")}
              </Button>
            </div>
          )}
        </>
      )}
    </Loaded>
  );
}
