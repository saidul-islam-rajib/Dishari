import { QueryClient } from "@tanstack/react-query";
import { ApiError } from "./api.ts";

const firstServerFault = 500;
const mostTries = 2;
const freshFor = 10_000;

export const createQueries = () =>
  new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: freshFor,
        retry: (tries, error) =>
          tries < mostTries &&
          error instanceof ApiError &&
          (error.status === 0 || error.status >= firstServerFault),
      },
    },
  });
